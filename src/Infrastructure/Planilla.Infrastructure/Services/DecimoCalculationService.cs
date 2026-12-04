// ====================================================================
// Planilla - DecimoCalculationService
//
// El décimo sale del devengado mes a mes del cuatrimestre, y el devengado
// lo da IDevengadoMensualService: planillas aprobadas de Pagly primero, y
// si un mes no tiene planilla, lo importado al migrar o escrito a mano.
// Así dejan de perderse los meses previos a Pagly y las planillas cuyo
// período cruza el borde del cuatrimestre (una planilla cuenta en el mes
// de su período trabajado).
//
// Los meses parciales (el primero y el último del cuatrimestre, que suele
// empezar el 16 y terminar el 15) se prorratean por los días que caen
// dentro del período cuando el mes NO viene de planillas; los meses de
// planilla ya traen exactamente lo que se pagó en ellos.
//
// Previsualizar no guarda nada: es lo que la pantalla enseña antes de
// crear la partida. Al calcular, los meses escritos a mano se guardan como
// devengado manual del empleado para que la liquidación y la ficha de
// renta los vean también.
// ====================================================================

using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Vorluno.Planilla.Application.DTOs;
using Vorluno.Planilla.Application.Helpers;
using Vorluno.Planilla.Application.Interfaces;
using Vorluno.Planilla.Domain.Entities;
using Vorluno.Planilla.Domain.Enums;
using Vorluno.Planilla.Infrastructure.Data;

namespace Vorluno.Planilla.Infrastructure.Services;

public class DecimoCalculationService : IDecimoCalculationService
{
    private readonly ApplicationDbContext _context;
    private readonly IPayrollConfigProvider _configProvider;
    private readonly IDevengadoMensualService _devengado;

    public DecimoCalculationService(
        ApplicationDbContext context,
        IPayrollConfigProvider configProvider,
        IDevengadoMensualService devengado)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _configProvider = configProvider ?? throw new ArgumentNullException(nameof(configProvider));
        _devengado = devengado ?? throw new ArgumentNullException(nameof(devengado));
    }

    public async Task<DecimoPreview> PrevisualizarAsync(
        DateTime periodoDesde, DateTime periodoHasta, DateTime fechaPago, int tenantId,
        IReadOnlyList<AjusteMesDecimo>? ajustes = null, CancellationToken ct = default,
        IReadOnlyList<AjusteDecimoPersona>? ajustesPersona = null)
    {
        var empleados = await _context.Empleados
            .AsNoTracking()
            .Where(e => e.TenantId == tenantId && e.EstaActivo && !e.IsDeleted)
            .OrderBy(e => e.Apellido).ThenBy(e => e.Nombre)
            .ToListAsync(ct);

        var taxConfig = await _configProvider.GetTaxConfigAsync(tenantId, fechaPago);
        var taxBrackets = await _configProvider.GetTaxBracketsAsync(tenantId, fechaPago.Year);
        var porAjuste = (ajustes ?? Array.Empty<AjusteMesDecimo>())
            .ToDictionary(a => (a.EmpleadoId, a.Anio, a.Mes), a => a.Monto);
        var porPersona = (ajustesPersona ?? Array.Empty<AjusteDecimoPersona>())
            .Where(a => a.Monto != 0m)
            .ToDictionary(a => a.EmpleadoId);
        var conSeguroEducativo = await DecimoConSeguroEducativoAsync(tenantId, ct);

        var lista = new List<EmpleadoDecimoPreview>();
        foreach (var empleado in empleados)
            lista.Add(await CalcularEmpleadoAsync(empleado, periodoDesde, periodoHasta, tenantId, taxConfig, taxBrackets,
                porAjuste, porPersona.GetValueOrDefault(empleado.Id), conSeguroEducativo, ct));

        return new DecimoPreview(lista);
    }

    public async Task<DecimoCalculationSummary> CalcularAsync(
        int planillaDecimoId, int tenantId,
        IReadOnlyList<AjusteMesDecimo>? ajustes = null, CancellationToken ct = default,
        IReadOnlyList<AjusteDecimoPersona>? ajustesPersona = null)
    {
        var planilla = await _context.PlanillasDecimo
            .Include(p => p.Detalles)
            .FirstOrDefaultAsync(p => p.Id == planillaDecimoId && p.TenantId == tenantId, ct)
            ?? throw new InvalidOperationException("Planilla de décimo no encontrada");

        if (planilla.Estado == EstadoDecimo.Pagada)
            throw new InvalidOperationException("No se puede recalcular una partida ya pagada: reábrela primero.");

        // Si no llegan ajustes por persona, se conservan los que la partida ya tenía:
        // recalcular no borra lo que alguien decidió y explicó.
        ajustesPersona ??= planilla.Detalles
            .Where(d => d.AjusteManual != 0m)
            .Select(d => new AjusteDecimoPersona(d.EmpleadoId, d.AjusteManual, d.MotivoAjuste ?? ""))
            .ToList();

        // Un ajuste por persona necesita su motivo: queda guardado en la partida.
        foreach (var a in ajustesPersona ?? Array.Empty<AjusteDecimoPersona>())
        {
            if (a.Monto != 0m && string.IsNullOrWhiteSpace(a.Motivo))
                throw new InvalidOperationException("Cada ajuste del décimo necesita su motivo.");
            if (a.Motivo?.Length > 300)
                throw new InvalidOperationException("El motivo del ajuste no puede pasar de 300 caracteres.");
        }

        var preview = await PrevisualizarAsync(
            planilla.PeriodoDesde, planilla.PeriodoHasta, planilla.FechaPago, tenantId, ajustes, ct, ajustesPersona);

        // Los meses escritos a mano se guardan como devengado manual del empleado:
        // desde ahí los verán la liquidación, la ficha de renta y el próximo décimo.
        foreach (var a in ajustes ?? Array.Empty<AjusteMesDecimo>())
        {
            if (a.Monto < 0) throw new InvalidOperationException("Un mes escrito a mano no puede ser negativo.");
            if (await _devengado.MesTienePlanillaAsync(a.EmpleadoId, a.Anio, a.Mes, ct))
                throw new InvalidOperationException(
                    $"El mes {a.Mes:D2}/{a.Anio} ya tiene planilla en Pagly: su devengado se toma de ahí y no se escribe a mano.");
            await _devengado.GuardarMesAsync(a.EmpleadoId, a.Anio, a.Mes,
                salario: a.Monto, vacaciones: 0m, extras: 0m, comision: 0m,
                origen: OrigenDevengado.Manual, nota: $"Escrito al crear el décimo {planilla.Numero}", ct: ct);
        }

        if (planilla.Detalles.Any())
        {
            _context.DetallesDecimo.RemoveRange(planilla.Detalles);
            planilla.Detalles.Clear();
        }

        var procesados = 0;
        foreach (var e in preview.Empleados)
        {
            // Un empleado sin nada devengado en el cuatrimestre (ni ajuste) no entra en la partida.
            if (e.TotalDevengado <= 0m && e.AjusteManual == 0m) continue;

            _context.DetallesDecimo.Add(new DetalleDecimo
            {
                TenantId = tenantId,
                PlanillaDecimoId = planilla.Id,
                EmpleadoId = e.EmpleadoId,
                DesgloseMensualJson = JsonSerializer.Serialize(
                    e.Meses.Select(m => new DesgloseMensualItem(m.Anio, m.Mes, m.Monto)).ToList()),
                TotalDevengado = e.TotalDevengado,
                MontoDecimo = e.MontoDecimo,
                DecimoSinDeducciones = e.DecimoSinDeducciones,
                AjusteManual = e.AjusteManual,
                MotivoAjuste = e.MotivoAjuste?.Trim(),
                CssEmpleado = e.CssEmpleado,
                CssPatrono = e.CssPatrono,
                SeEmpleado = e.SeEmpleado,
                SePatrono = e.SePatrono,
                ISR = e.Isr,
                TotalDeducciones = e.TotalDeducciones,
                NetoPago = e.NetoPago,
                CreatedAt = DateTime.UtcNow
            });
            procesados++;
        }

        var conDatos = preview.Empleados.Where(e => e.TotalDevengado > 0m || e.AjusteManual != 0m).ToList();
        planilla.TotalDevengado = conDatos.Sum(e => e.TotalDevengado);
        planilla.TotalDecimo = conDatos.Sum(e => e.MontoDecimo);
        planilla.TotalCssEmpleado = conDatos.Sum(e => e.CssEmpleado);
        planilla.TotalCssPatrono = conDatos.Sum(e => e.CssPatrono);
        planilla.TotalSeEmpleado = conDatos.Sum(e => e.SeEmpleado);
        planilla.TotalSePatrono = conDatos.Sum(e => e.SePatrono);
        planilla.TotalISR = conDatos.Sum(e => e.Isr);
        planilla.TotalNetoPago = conDatos.Sum(e => e.NetoPago);
        planilla.Estado = EstadoDecimo.Calculada;
        planilla.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(ct);
        return new DecimoCalculationSummary(procesados, planilla.TotalDecimo);
    }

    // ────────────────────────────────────────────────────────────────

    private async Task<EmpleadoDecimoPreview> CalcularEmpleadoAsync(
        Empleado empleado, DateTime desde, DateTime hasta, int tenantId,
        PayrollTaxConfigDto? taxConfig, List<TaxBracketDto> taxBrackets,
        Dictionary<(int, int, int), decimal> porAjuste, AjusteDecimoPersona? ajustePersona,
        bool conSeguroEducativo, CancellationToken ct)
    {
        var meses = await _devengado.ObtenerMesesAsync(empleado.Id, desde, hasta, ct);
        var deLasPlanillas = await PlanillasDentroDelPeriodoAsync(empleado.Id, tenantId, desde, hasta, ct);

        var filas = new List<MesDecimo>();
        var devengadoSinDeducciones = 0m;
        foreach (var m in meses)
        {
            var fraccion = FraccionDelMesDentroDelPeriodo(m.Anio, m.Mes, desde, hasta);
            var clave = (empleado.Id, m.Anio, m.Mes);

            if (porAjuste.TryGetValue(clave, out var manual))
            {
                // Lo escrito a mano manda, salvo que el mes venga de una planilla de Pagly.
                if (m.Origen != OrigenDevengado.Planilla)
                {
                    filas.Add(new MesDecimo(m.Anio, m.Mes, RoundingPolicy.Round(manual), OrigenDevengado.Manual, fraccion, Array.Empty<string>()));
                    continue;
                }
            }

            var dePlanilla = deLasPlanillas.TryGetValue((m.Anio, m.Mes), out var dp) ? dp : (Monto: 0m, SinDeducciones: 0m, Numeros: new List<string>());
            if (m.Origen == OrigenDevengado.Planilla) devengadoSinDeducciones += dePlanilla.SinDeducciones;
            var numeros = m.Origen == OrigenDevengado.Planilla ? dePlanilla.Numeros : new List<string>();
            var monto = m.Origen switch
            {
                // Solo la parte de cada planilla que cae dentro del período: en el
                // cuatrimestre del 16/04 al 15/08 no entran la quincena del 1 al 15
                // de abril ni la del 16 al 31 de agosto, aunque sean del mismo mes.
                OrigenDevengado.Planilla => dePlanilla.Monto,
                OrigenDevengado.SinDatos => 0m,
                // Un mes importado/manual es un mes completo: si el período solo
                // cubre parte de él, se prorratea por días.
                _ => RoundingPolicy.Round(m.Total * fraccion),
            };
            filas.Add(new MesDecimo(m.Anio, m.Mes, monto, m.Origen, fraccion, numeros));
        }

        var totalDev = RoundingPolicy.Round(filas.Sum(f => f.Monto));

        // El décimo tiene dos partes. Lo que sale de planillas «Sin deducciones» se
        // paga igual: sin CSS, SE ni ISR (y no va al SIPE ni a la renta). El resto,
        // más el ajuste escrito a mano, lleva los descuentos del décimo.
        var decimoSinDed = RoundingPolicy.Round(devengadoSinDeducciones / 12m);
        var ajuste = RoundingPolicy.Round(ajustePersona?.Monto ?? 0m);
        var decimoConDed = Math.Max(0m, RoundingPolicy.Round((totalDev - devengadoSinDeducciones) / 12m) + ajuste);
        var montoDecimo = decimoConDed + decimoSinDed;

        // CSS reducida del décimo: 7.25 % empleado / 10.75 % patronal
        // (Ley 51/2005 Art. 96.4-96.5).
        var cssEmp = RoundingPolicy.Round(decimoConDed * PayrollConstants.CssTasaDecimoEmpleado);
        var cssPat = RoundingPolicy.Round(decimoConDed * PayrollConstants.CssTasaDecimoPatronal);

        // Seguro Educativo: según la regla de la empresa (Configuración).
        var seActivo = conSeguroEducativo && empleado.IsSubjectToEducationalInsurance;
        var seEmp = seActivo ? RoundingPolicy.Round(decimoConDed * PayrollConstants.SeTasaEmpleado) : 0m;
        var sePat = seActivo ? RoundingPolicy.Round(decimoConDed * PayrollConstants.SeTasaPatronal) : 0m;

        var isr = 0m;
        if (empleado.IsSubjectToIncomeTax && taxBrackets.Count > 0 && decimoConDed > 0m)
        {
            // ISR del décimo. El impuesto del año se proyecta igual que en la
            // planilla: salario mensual × 13 (doce meses y el décimo) → tramos del
            // art. 700. De ese impuesto, al décimo le toca 1/13 (las quincenas
            // retienen el impuesto anual ÷ 26, o sea 24/26 = 12/13), y cada partida
            // carga su parte según lo que pesa frente a un mes de salario.
            // Antes se sumaba el décimo al salario y se cobraba 1/13 entero en cada
            // partida: quien ganaba 650 (exento en el año) pagaba renta y algunos
            // netos quedaban negativos.
            var salarioMensual = empleado.SalarioBase > 0m
                ? empleado.SalarioBase
                : SalarioDelUltimoMes(filas);

            if (salarioMensual > 0m)
            {
                var depDeduccion = 0m;
                if (taxConfig != null)
                {
                    var validDeps = Math.Min(empleado.Dependents, taxConfig.MaxDependents);
                    depDeduccion = validDeps * taxConfig.DependentDeductionAmount;
                }
                // El Seguro Educativo no se deduce de la base del ISR (Ley 8 de 2010, Art. 24).
                var netGravable = Math.Max(0m, salarioMensual * 13m - depDeduccion);
                var isrAnual = CalcularIsrAnual(netGravable, taxBrackets);
                isr = RoundingPolicy.Round(isrAnual / 13m * (decimoConDed / salarioMensual));
            }
        }

        var totalDed = cssEmp + seEmp + isr;
        return new EmpleadoDecimoPreview(
            empleado.Id,
            $"{empleado.Nombre} {empleado.Apellido}".Trim(),
            empleado.NumeroIdentificacion,
            filas,
            totalDev, montoDecimo,
            cssEmp, cssPat, seEmp, sePat, isr,
            totalDed, montoDecimo - totalDed,
            decimoSinDed, ajuste, ajuste != 0m ? ajustePersona?.Motivo : null);
    }

    /// <summary>Regla de la empresa: si el décimo lleva Seguro Educativo (sí si no hay configuración).</summary>
    private async Task<bool> DecimoConSeguroEducativoAsync(int tenantId, CancellationToken ct)
    {
        var ahora = DateTime.UtcNow;
        var regla = await _context.PayrollTaxConfigurations
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.IsActive && c.EffectiveStartDate <= ahora
                     && (c.EffectiveEndDate == null || c.EffectiveEndDate >= ahora))
            .OrderByDescending(c => c.EffectiveStartDate)
            .Select(c => (bool?)c.DecimoConSeguroEducativo)
            .FirstOrDefaultAsync(ct);
        return regla ?? true;
    }

    /// <summary>
    /// Lo devengado en planillas de Pagly dentro del período, por mes (el del
    /// inicio de cada planilla, como en el devengado mensual), con los números
    /// de las planillas que aportan. Una planilla que cae entera dentro cuenta
    /// completa; una que lo cruza (p. ej. una mensual de abril en un período que
    /// empieza el 16) cuenta por los días que caen dentro; una que queda fuera no
    /// cuenta. El bruto se toma igual que en el devengado: sin gastos de
    /// representación.
    /// </summary>
    private async Task<Dictionary<(int, int), (decimal Monto, decimal SinDeducciones, List<string> Numeros)>> PlanillasDentroDelPeriodoAsync(
        int empleadoId, int tenantId, DateTime desde, DateTime hasta, CancellationToken ct)
    {
        var inicio = desde.Date;
        var fin = hasta.Date;

        var filas = await _context.PayrollDetails
            .AsNoTracking()
            .Where(d => d.TenantId == tenantId && d.EmpleadoId == empleadoId
                     && d.PayrollHeader!.PeriodStartDate <= fin
                     && d.PayrollHeader.PeriodEndDate >= inicio
                     && (d.PayrollHeader.Status == PayrollStatus.Approved || d.PayrollHeader.Status == PayrollStatus.Paid))
            .Select(d => new
            {
                d.PayrollHeader!.PeriodStartDate,
                d.PayrollHeader.PeriodEndDate,
                d.PayrollHeader.PayrollNumber,
                d.GrossPay,
                d.GastoRepresentacion,
                d.PayrollHeader.TipoPlanilla,
            })
            .ToListAsync(ct);

        return filas
            .Select(f =>
            {
                var bruto = f.GrossPay - Math.Min(f.GastoRepresentacion, f.GrossPay);
                return (Clave: (f.PeriodStartDate.Year, f.PeriodStartDate.Month), f.PayrollNumber,
                        Monto: bruto * ParteDentroDelPeriodo(f.PeriodStartDate, f.PeriodEndDate, inicio, fin),
                        SinDed: f.TipoPlanilla == TipoPlanilla.SinDeducciones);
            })
            .Where(x => x.Monto != 0m)
            .GroupBy(x => x.Clave)
            .ToDictionary(g => g.Key, g => (RoundingPolicy.Round(g.Sum(x => x.Monto)),
                RoundingPolicy.Round(g.Where(x => x.SinDed).Sum(x => x.Monto)),
                g.Select(x => x.PayrollNumber).Distinct().OrderBy(x => x).ToList()));
    }

    /// <summary>Qué parte de los días de una planilla cae dentro del período (1 = completa).</summary>
    public static decimal ParteDentroDelPeriodo(DateTime planillaDesde, DateTime planillaHasta, DateTime desde, DateTime hasta)
    {
        var pd = planillaDesde.Date;
        var ph = planillaHasta.Date;
        var d = desde.Date > pd ? desde.Date : pd;
        var h = hasta.Date < ph ? hasta.Date : ph;
        if (h < d) return 0m;
        var dentro = (decimal)(h - d).TotalDays + 1m;
        var total = (decimal)(ph - pd).TotalDays + 1m;
        return dentro >= total ? 1m : dentro / total;
    }

    /// <summary>Salario de un mes completo deducido del último mes con devengado (si la ficha no tiene salario).</summary>
    private static decimal SalarioDelUltimoMes(List<MesDecimo> filas)
    {
        var ultimo = filas.LastOrDefault(f => f.Monto > 0m);
        if (ultimo is null) return 0m;
        return ultimo.Fraccion > 0m ? RoundingPolicy.Round(ultimo.Monto / ultimo.Fraccion) : ultimo.Monto;
    }

    /// <summary>
    /// Qué parte de un mes cae dentro del período (1 = completo). El cuatrimestre
    /// del décimo suele ir del 16 al 15, así que el primero y el último mes son
    /// parciales.
    /// </summary>
    public static decimal FraccionDelMesDentroDelPeriodo(int anio, int mes, DateTime desde, DateTime hasta)
    {
        var primero = new DateTime(anio, mes, 1);
        var ultimo = primero.AddMonths(1).AddDays(-1);
        var d = desde.Date > primero ? desde.Date : primero;
        var h = hasta.Date < ultimo ? hasta.Date : ultimo;
        if (h < d) return 0m;
        var dias = (decimal)(h - d).TotalDays + 1m;
        return Math.Round(dias / DateTime.DaysInMonth(anio, mes), 4);
    }

    private static decimal CalcularIsrAnual(decimal netGravable, List<TaxBracketDto> brackets)
    {
        var ordered = brackets.OrderBy(b => b.MinIncome).ToList();

        TaxBracketDto? bracket = null;
        foreach (var b in ordered)
        {
            if (netGravable > b.MinIncome)
                bracket = b;
            else
                break;
        }

        if (bracket == null) return 0m;

        var excess = netGravable - bracket.MinIncome;
        var bracketTax = RoundingPolicy.CalculatePercentage(excess, bracket.Rate);
        return RoundingPolicy.Round(bracket.FixedAmount + bracketTax);
    }
}
