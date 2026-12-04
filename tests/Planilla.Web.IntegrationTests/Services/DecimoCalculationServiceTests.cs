// ====================================================================
// Tests de DecimoCalculationService
//
// Lo que importa: el devengado del cuatrimestre sale de la fuente única
// (planillas de Pagly y, si un mes no tiene planilla, lo importado o
// escrito a mano), los meses parciales de lo importado se prorratean,
// previsualizar no guarda nada, y al calcular lo escrito a mano queda
// como devengado manual del empleado.
// ====================================================================

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Vorluno.Planilla.Application.DTOs;
using Vorluno.Planilla.Application.Interfaces;
using Vorluno.Planilla.Domain.Entities;
using Vorluno.Planilla.Domain.Enums;
using Vorluno.Planilla.Infrastructure.Data;
using Vorluno.Planilla.Infrastructure.Services;
using Xunit;

namespace Vorluno.Planilla.Web.IntegrationTests.Services;

public class DecimoCalculationServiceTests
{
    private const int TenantId = 1;
    private const int EmpleadoId = 10;

    // Cuatrimestre típico de la primera partida: 16/12 → 15/04.
    private static readonly DateTime Desde = new(2025, 12, 16);
    private static readonly DateTime Hasta = new(2026, 4, 15);
    private static readonly DateTime Pago = new(2026, 4, 15);

    private static (ApplicationDbContext db, DecimoCalculationService servicio) Nuevo(IPayrollConfigProvider? config = null)
    {
        var tenant = new TenantFijo();
        var db = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"decimo-{Guid.NewGuid()}")
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options,
            currentUserService: null, tenantContext: tenant);
        var devengado = new DevengadoMensualService(db, tenant);
        return (db, new DecimoCalculationService(db, config ?? new ConfigSinIsr(), devengado));
    }

    private static void Empleado(ApplicationDbContext db, int id = EmpleadoId, decimal salario = 700m, bool conIsr = false) => db.Empleados.Add(new Empleado
    {
        Id = id, TenantId = TenantId, Nombre = "Belisa", Apellido = "Belloso", NumeroIdentificacion = $"8-809-{id}",
        SalarioBase = salario, EstaActivo = true, IsSubjectToEducationalInsurance = true, IsSubjectToIncomeTax = conIsr,
    });

    private static void Planilla(ApplicationDbContext db, int id, DateTime inicio, DateTime fin, decimal bruto,
        params (int Empleado, decimal Bruto)[] otros)
    {
        db.PayrollHeaders.Add(new PayrollHeader
        {
            Id = id, TenantId = TenantId, PayrollNumber = $"2026-{id:D3}",
            PeriodStartDate = inicio, PeriodEndDate = fin, PayDate = fin,
            PayPeriodType = PayPeriodType.Quincenal, Status = PayrollStatus.Approved,
        });
        db.PayrollDetails.Add(new PayrollDetail
        {
            Id = id * 100, TenantId = TenantId, PayrollHeaderId = id, EmpleadoId = EmpleadoId, GrossPay = bruto,
        });
        var n = 1;
        foreach (var (empleado, b) in otros)
            db.PayrollDetails.Add(new PayrollDetail
            {
                Id = id * 100 + n++, TenantId = TenantId, PayrollHeaderId = id, EmpleadoId = empleado, GrossPay = b,
            });
    }

    // Segunda partida: del 16/04 al 15/08, con planillas quincenales de abril a agosto completos.
    private static readonly DateTime DesdeAgo = new(2026, 4, 16);
    private static readonly DateTime HastaAgo = new(2026, 8, 15);
    private static readonly DateTime PagoAgo = new(2026, 8, 15);

    private static void QuincenasDeAbrilAAgosto(ApplicationDbContext db, decimal bruto, params (int Empleado, decimal Bruto)[] otros)
    {
        var id = 1;
        for (var mes = 4; mes <= 8; mes++)
        {
            var ultimo = DateTime.DaysInMonth(2026, mes);
            Planilla(db, id++, new(2026, mes, 1), new(2026, mes, 15), bruto, otros);
            Planilla(db, id++, new(2026, mes, 16), new(2026, mes, ultimo), bruto, otros);
        }
    }

    [Fact]
    public async Task LasQuincenasFueraDelPeriodoNoCuentan__AunqueSeanDelMismoMes()
    {
        // Caso real (Colegio Armonía, agosto 2026): contaba abril y agosto enteros,
        // cinco meses en lugar de cuatro, y el décimo salía 25 % más alto.
        var (db, servicio) = Nuevo();
        Empleado(db, salario: 650m);
        QuincenasDeAbrilAAgosto(db, 325m);
        await db.SaveChangesAsync();

        var e = (await servicio.PrevisualizarAsync(DesdeAgo, HastaAgo, PagoAgo, TenantId)).Empleados.Single();

        e.Meses.Single(m => m.Mes == 4).Monto.Should().Be(325m, "solo la quincena del 16 al 30 de abril");
        e.Meses.Single(m => m.Mes == 4).Planillas.Should().Equal("2026-002");
        e.Meses.Single(m => m.Mes == 8).Monto.Should().Be(325m, "solo la quincena del 1 al 15 de agosto");
        e.Meses.Single(m => m.Mes == 8).Planillas.Should().Equal("2026-009");
        e.TotalDevengado.Should().Be(2_600m, "cuatro meses de 650");
        e.MontoDecimo.Should().Be(216.67m);
    }

    [Fact]
    public async Task UnaPlanillaQueCruzaElInicioDelPeriodo__CuentaPorLosDiasQueCaenDentro()
    {
        var (db, servicio) = Nuevo();
        Empleado(db);
        // Planilla mensual de abril: del 16 al 30 son 15 de 30 días.
        Planilla(db, 1, new(2026, 4, 1), new(2026, 4, 30), 700m);
        await db.SaveChangesAsync();

        var e = (await servicio.PrevisualizarAsync(DesdeAgo, HastaAgo, PagoAgo, TenantId)).Empleados.Single();

        e.Meses.Single(m => m.Mes == 4).Monto.Should().Be(350m);
    }

    [Fact]
    public async Task ElIsrDelDecimoEsSuParteDelImpuestoDelAnio__YQuienEstaExentoNoPaga()
    {
        // 1,250 × 13 = 16,250 → (16,250 − 11,000) × 15 % = 787.50 al año.
        // Al décimo le toca 1/13 (60.58), y esta partida pesa 416.67 / 1,250 de un mes: 20.19.
        // Quien gana 650 (650 × 13 = 8,450) está exento en el año y no paga renta en el décimo.
        var (db, servicio) = Nuevo(new ConfigConIsr());
        Empleado(db, salario: 1_250m, conIsr: true);
        Empleado(db, id: 11, salario: 650m, conIsr: true);
        QuincenasDeAbrilAAgosto(db, 625m, (11, 325m));
        await db.SaveChangesAsync();

        var p = await servicio.PrevisualizarAsync(DesdeAgo, HastaAgo, PagoAgo, TenantId);
        var conRenta = p.Empleados.Single(x => x.EmpleadoId == EmpleadoId);
        var exento = p.Empleados.Single(x => x.EmpleadoId == 11);

        conRenta.MontoDecimo.Should().Be(416.67m);
        conRenta.Isr.Should().Be(20.19m);
        conRenta.NetoPago.Should().BeGreaterThan(0m);
        exento.MontoDecimo.Should().Be(216.67m);
        exento.Isr.Should().Be(0m);
    }

    /// <summary>Planillas «Sin deducciones» de 16/04 a 15/08 (ocho quincenas) con el mismo monto.</summary>
    private static void SinDeduccionesDeAbrilAAgosto(ApplicationDbContext db, decimal bruto)
    {
        var id = 101;
        foreach (var (desde, hasta) in new[]
                 {
                     (new DateTime(2026, 4, 16), new DateTime(2026, 4, 30)), (new DateTime(2026, 5, 1), new DateTime(2026, 5, 15)),
                     (new DateTime(2026, 5, 16), new DateTime(2026, 5, 31)), (new DateTime(2026, 6, 1), new DateTime(2026, 6, 15)),
                     (new DateTime(2026, 6, 16), new DateTime(2026, 6, 30)), (new DateTime(2026, 7, 1), new DateTime(2026, 7, 15)),
                     (new DateTime(2026, 7, 16), new DateTime(2026, 7, 31)), (new DateTime(2026, 8, 1), new DateTime(2026, 8, 15)),
                 })
        {
            Planilla(db, id, desde, hasta, bruto);
            db.PayrollHeaders.Local.Single(p => p.Id == id).TipoPlanilla = TipoPlanilla.SinDeducciones;
            id++;
        }
    }

    [Fact]
    public async Task LaParteQueSaleDeLoPagadoSinDeducciones__VaSinDescuentos()
    {
        // Colegio Armonía: su «décimo especial» sale de la planilla especial y se paga sin descuentos.
        var (db, servicio) = Nuevo();
        Empleado(db, salario: 650m);
        QuincenasDeAbrilAAgosto(db, 325m);
        SinDeduccionesDeAbrilAAgosto(db, 100m);
        await db.SaveChangesAsync();

        var e = (await servicio.PrevisualizarAsync(DesdeAgo, HastaAgo, PagoAgo, TenantId)).Empleados.Single();

        e.TotalDevengado.Should().Be(3_400m, "2,600 con descuentos + 800 sin deducciones");
        e.DecimoSinDeducciones.Should().Be(66.67m);
        e.MontoDecimo.Should().Be(216.67m + 66.67m);
        e.CssEmpleado.Should().Be(15.71m, "7.25 % solo sobre los 216.67 con descuentos");
        e.SeEmpleado.Should().Be(2.71m, "1.25 % solo sobre los 216.67");
        e.NetoPago.Should().Be(e.MontoDecimo - e.CssEmpleado - e.SeEmpleado);
    }

    [Fact]
    public async Task SiLaEmpresaNoCobraSeguroEducativoEnElDecimo__NoSeCobra()
    {
        var (db, servicio) = Nuevo();
        Empleado(db, salario: 650m);
        QuincenasDeAbrilAAgosto(db, 325m);
        db.PayrollTaxConfigurations.Add(new PayrollTaxConfiguration
        {
            TenantId = TenantId, EffectiveStartDate = new DateTime(2020, 1, 1), IsActive = true,
            Description = "Colegio", DecimoConSeguroEducativo = false,
        });
        await db.SaveChangesAsync();

        var e = (await servicio.PrevisualizarAsync(DesdeAgo, HastaAgo, PagoAgo, TenantId)).Empleados.Single();

        e.SeEmpleado.Should().Be(0m);
        e.SePatrono.Should().Be(0m);
        e.CssEmpleado.Should().Be(15.71m, "la CSS del décimo no cambia");
    }

    [Fact]
    public async Task UnAjustePorPersona__NecesitaMotivo_SeGuarda_YNoSePierdeAlRecalcular()
    {
        // Colegio Armonía: a quien estuvo de licencia le pagaron el décimo como si hubiera trabajado.
        var (db, servicio) = Nuevo();
        Empleado(db, salario: 650m);
        QuincenasDeAbrilAAgosto(db, 325m);
        db.PlanillasDecimo.Add(new PlanillaDecimo
        {
            Id = 1, TenantId = TenantId, Numero = "DEC-2026-02",
            PeriodoDesde = DesdeAgo, PeriodoHasta = HastaAgo, FechaPago = PagoAgo, Estado = EstadoDecimo.Borrador,
        });
        await db.SaveChangesAsync();

        var sinMotivo = () => servicio.CalcularAsync(1, TenantId, ajustesPersona: new[] { new AjusteDecimoPersona(EmpleadoId, 16.67m, " ") });
        await sinMotivo.Should().ThrowAsync<InvalidOperationException>().WithMessage("*motivo*");

        await servicio.CalcularAsync(1, TenantId, ajustesPersona: new[] { new AjusteDecimoPersona(EmpleadoId, 16.67m, "Licencia contada como trabajada") });
        var d = await db.DetallesDecimo.SingleAsync();
        d.AjusteManual.Should().Be(16.67m);
        d.MotivoAjuste.Should().Be("Licencia contada como trabajada");
        d.MontoDecimo.Should().Be(233.34m, "216.67 del devengado + 16.67 del ajuste");
        d.CssEmpleado.Should().Be(16.92m, "el ajuste lleva los descuentos del décimo");

        await servicio.CalcularAsync(1, TenantId);
        (await db.DetallesDecimo.SingleAsync()).AjusteManual.Should().Be(16.67m, "recalcular sin mandar ajustes conserva los guardados");
    }

    [Theory]
    [InlineData("2026-04-01", "2026-04-15", "0")]     // antes del período
    [InlineData("2026-04-16", "2026-04-30", "1")]     // entera dentro
    [InlineData("2026-04-01", "2026-04-30", "0.5")]   // 15 de 30 días
    [InlineData("2026-08-16", "2026-08-31", "0")]     // después del período
    public void LaParteDeUnaPlanillaSaleDeSusDiasDentroDelPeriodo(string desde, string hasta, string esperada)
    {
        DecimoCalculationService.ParteDentroDelPeriodo(DateTime.Parse(desde), DateTime.Parse(hasta), DesdeAgo, HastaAgo)
            .Should().Be(decimal.Parse(esperada, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task ElDevengadoSumaPlanillasYMesesImportados__ConLosParcialesProrrateados()
    {
        var (db, servicio) = Nuevo();
        Empleado(db);
        // Enero y febrero con planillas de Pagly (dos quincenas cada uno).
        Planilla(db, 1, new(2026, 1, 1), new(2026, 1, 15), 350m);
        Planilla(db, 2, new(2026, 1, 16), new(2026, 1, 31), 350m);
        Planilla(db, 3, new(2026, 2, 1), new(2026, 2, 15), 350m);
        // Diciembre y marzo vienen de la importación (meses completos).
        db.DevengadosMensuales.AddRange(
            new DevengadoMensual { TenantId = TenantId, EmpleadoId = EmpleadoId, Anio = 2025, Mes = 12, Salario = 620m, Origen = OrigenDevengado.Importado },
            new DevengadoMensual { TenantId = TenantId, EmpleadoId = EmpleadoId, Anio = 2026, Mes = 3, Salario = 700m, Origen = OrigenDevengado.Importado });
        await db.SaveChangesAsync();

        var p = await servicio.PrevisualizarAsync(Desde, Hasta, Pago, TenantId);
        var e = p.Empleados.Single();

        e.Meses.Should().HaveCount(5, "diciembre, enero, febrero, marzo y abril");
        var dic = e.Meses.Single(m => m.Anio == 2025 && m.Mes == 12);
        dic.Origen.Should().Be(OrigenDevengado.Importado);
        dic.Monto.Should().Be(319.98m, "del 16 al 31 son 16 de 31 días: 620 × 0.5161");
        e.Meses.Single(m => m.Mes == 1).Monto.Should().Be(700m, "las dos quincenas de enero");
        e.Meses.Single(m => m.Mes == 1).Planillas.Should().HaveCount(2);
        e.Meses.Single(m => m.Mes == 3).Monto.Should().Be(700m, "marzo cae completo dentro del período");
        e.Meses.Single(m => m.Mes == 4).Origen.Should().Be(OrigenDevengado.SinDatos);
        e.TieneMesesSinDatos.Should().BeTrue();

        e.TotalDevengado.Should().Be(319.98m + 700m + 350m + 700m);
        e.MontoDecimo.Should().Be(Math.Round(e.TotalDevengado / 12m, 2));
        e.CssEmpleado.Should().Be(Math.Round(e.MontoDecimo * 0.0725m, 2));
        e.SeEmpleado.Should().Be(Math.Round(e.MontoDecimo * 0.0125m, 2));
        e.NetoPago.Should().Be(e.MontoDecimo - e.CssEmpleado - e.SeEmpleado);
    }

    [Fact]
    public async Task PrevisualizarNoGuardaNada__YElMesEscritoAManoManda()
    {
        var (db, servicio) = Nuevo();
        Empleado(db);
        Planilla(db, 1, new(2026, 1, 1), new(2026, 1, 15), 350m);
        await db.SaveChangesAsync();

        var ajustes = new[] { new AjusteMesDecimo(EmpleadoId, 2026, 3, 700m) };
        var p = await servicio.PrevisualizarAsync(Desde, Hasta, Pago, TenantId, ajustes);
        var marzo = p.Empleados.Single().Meses.Single(m => m.Mes == 3);

        marzo.Monto.Should().Be(700m);
        marzo.Origen.Should().Be(OrigenDevengado.Manual);
        (await db.DevengadosMensuales.CountAsync()).Should().Be(0, "previsualizar no escribe");
        (await db.DetallesDecimo.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task UnMesDePlanillaNoSeDejaPisarAMano()
    {
        var (db, servicio) = Nuevo();
        Empleado(db);
        Planilla(db, 1, new(2026, 1, 1), new(2026, 1, 15), 350m);
        db.PlanillasDecimo.Add(new PlanillaDecimo
        {
            Id = 1, TenantId = TenantId, Numero = "DEC-2026-01",
            PeriodoDesde = Desde, PeriodoHasta = Hasta, FechaPago = Pago, Estado = EstadoDecimo.Borrador,
        });
        await db.SaveChangesAsync();

        var acto = () => servicio.CalcularAsync(1, TenantId, new[] { new AjusteMesDecimo(EmpleadoId, 2026, 1, 9_999m) });

        await acto.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*ya tiene planilla en Pagly*");
    }

    [Fact]
    public async Task CalcularGuardaDetallesYDejaElMesManualComoDevengado()
    {
        var (db, servicio) = Nuevo();
        Empleado(db);
        Planilla(db, 1, new(2026, 1, 1), new(2026, 1, 15), 350m);
        db.PlanillasDecimo.Add(new PlanillaDecimo
        {
            Id = 1, TenantId = TenantId, Numero = "DEC-2026-01",
            PeriodoDesde = Desde, PeriodoHasta = Hasta, FechaPago = Pago, Estado = EstadoDecimo.Borrador,
        });
        await db.SaveChangesAsync();

        var r = await servicio.CalcularAsync(1, TenantId, new[] { new AjusteMesDecimo(EmpleadoId, 2026, 3, 700m) });

        r.EmpleadosProcesados.Should().Be(1);
        var detalle = await db.DetallesDecimo.SingleAsync();
        detalle.TotalDevengado.Should().Be(1_050m, "350 de la quincena + 700 escritos a mano");
        detalle.MontoDecimo.Should().Be(87.50m);

        var planilla = await db.PlanillasDecimo.SingleAsync();
        planilla.Estado.Should().Be(EstadoDecimo.Calculada);
        planilla.TotalDecimo.Should().Be(87.50m);

        var manual = await db.DevengadosMensuales.SingleAsync();
        manual.Mes.Should().Be(3);
        manual.Salario.Should().Be(700m);
        manual.Origen.Should().Be(OrigenDevengado.Manual);
    }

    [Fact]
    public async Task UnaPartidaPagadaNoSeRecalcula()
    {
        var (db, servicio) = Nuevo();
        Empleado(db);
        db.PlanillasDecimo.Add(new PlanillaDecimo
        {
            Id = 1, TenantId = TenantId, Numero = "DEC-2026-01",
            PeriodoDesde = Desde, PeriodoHasta = Hasta, FechaPago = Pago, Estado = EstadoDecimo.Pagada,
        });
        await db.SaveChangesAsync();

        var acto = () => servicio.CalcularAsync(1, TenantId);

        await acto.Should().ThrowAsync<InvalidOperationException>().WithMessage("*reábrela primero*");
    }

    [Theory]
    [InlineData(2025, 12, "0.5161")]  // del 16 al 31: 16 de 31 días
    [InlineData(2026, 1, "1.0000")]   // mes entero dentro del período
    [InlineData(2026, 4, "0.5000")]   // del 1 al 15: 15 de 30 días
    public void LaFraccionDelMesSaleDeLosDiasDentroDelPeriodo(int anio, int mes, string esperada)
    {
        DecimoCalculationService.FraccionDelMesDentroDelPeriodo(anio, mes, Desde, Hasta)
            .Should().Be(decimal.Parse(esperada, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Sin tramos de ISR: el décimo de estos tests no lleva renta.</summary>
    private class ConfigSinIsr : IPayrollConfigProvider
    {
        public Task<PayrollTaxConfigDto?> GetTaxConfigAsync(int companyId, DateTime effectiveDate)
            => Task.FromResult<PayrollTaxConfigDto?>(null);
        public Task<List<TaxBracketDto>> GetTaxBracketsAsync(int companyId, int year)
            => Task.FromResult(new List<TaxBracketDto>());
    }

    /// <summary>Tramos del art. 700 del Código Fiscal (renta anual).</summary>
    private class ConfigConIsr : IPayrollConfigProvider
    {
        public Task<PayrollTaxConfigDto?> GetTaxConfigAsync(int companyId, DateTime effectiveDate)
            => Task.FromResult<PayrollTaxConfigDto?>(null);
        public Task<List<TaxBracketDto>> GetTaxBracketsAsync(int companyId, int year)
            => Task.FromResult(new List<TaxBracketDto>
            {
                new(1, TenantId, year, 1, "Exento", 0m, 11_000m, 0m, 0m),
                new(2, TenantId, year, 2, "15 %", 11_000m, 50_000m, 15m, 0m),
                new(3, TenantId, year, 3, "25 %", 50_000m, null, 25m, 5_850m),
            });
    }

    private class TenantFijo : ITenantContext
    {
        public int TenantId => 1;
        public TenantRole TenantRole => TenantRole.Owner;
        public string? UserId => null;
        public bool IsSystemAdmin => false;
        public bool HasTenant => true;
        public Task SetTenantAsync(int tenantId) => Task.CompletedTask;
        public Task<Tenant?> GetCurrentTenantAsync() => Task.FromResult<Tenant?>(null);
        public bool HasRole(TenantRole role) => true;
        public bool IsAdminOrOwner() => true;
        public void Clear() { }
    }
}
