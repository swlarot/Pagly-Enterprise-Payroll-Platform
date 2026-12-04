// ====================================================================
// Planilla - PayrollTaxConfiguration Entity
// Source: Core360 Stage 2
// Portado: 2025-12-26
// Descripción: Configuración de tasas de CSS, Seguro Educativo e ISR
//              con effective dating para períodos escalonados (Ley 462)
// ====================================================================

using System.ComponentModel.DataAnnotations;
using Vorluno.Planilla.Domain.Interfaces;

namespace Vorluno.Planilla.Domain.Entities;

/// <summary>
/// Configuración de tasas e impuestos de planilla con vigencia temporal.
/// Maneja tasas escalonadas de CSS según Ley 462 de Panamá.
/// </summary>
public class PayrollTaxConfiguration : ITenantEntity
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// ID del tenant al que pertenece esta configuración
    /// </summary>
    [Required]
    public int TenantId { get; set; }

    /// <summary>
    /// Fecha de inicio de vigencia de esta configuración
    /// </summary>
    [Required]
    public DateTime EffectiveStartDate { get; set; }

    /// <summary>
    /// Fecha de fin de vigencia. Null = configuración vigente actual
    /// </summary>
    public DateTime? EffectiveEndDate { get; set; }

    /// <summary>
    /// Descripción del período (ej: "Período escalonamiento CSS - Fase 1")
    /// </summary>
    [MaxLength(200)]
    public string Description { get; set; } = string.Empty;

    // ========== TASAS CSS (Caja de Seguro Social) ==========

    /// <summary>
    /// Tasa de aporte CSS del empleado (9.75%)
    /// </summary>
    [Required]
    [Range(0, 100)]
    public decimal CssEmployeeRate { get; set; }

    /// <summary>
    /// Tasa base de aporte CSS del empleador.
    /// Escalonada según Reforma CSS: hasta feb. 2027: 13.25% → mar. 2027-feb. 2029: 14.25% → desde mar. 2029: 15.25%
    /// </summary>
    [Required]
    [Range(0, 100)]
    public decimal CssEmployerBaseRate { get; set; }

    // Primas de riesgo profesional. La Caja de Seguro Social clasifica a cada
    // empleador en una clase según su actividad económica y le asigna la prima
    // correspondiente (Acuerdo N°2 de 1995): I 0.56, II 0.98, III 2.10, IV 3.64
    // y V 5.67. No es una tasa que la empresa elija.
    //
    // Estos tres campos guardan las clases I, III y V como referencia; el valor
    // que se cobra sale de CssRiskPercentage del empleado.

    /// <summary>Prima de riesgo profesional, Clase I — 0.56% (oficinas, administración, comercio).</summary>
    [Required]
    [Range(0, 100)]
    public decimal CssRiskRateLow { get; set; }

    /// <summary>Prima de riesgo profesional, Clase III — 2.10% (transporte, manufactura).</summary>
    [Required]
    [Range(0, 100)]
    public decimal CssRiskRateMedium { get; set; }

    /// <summary>Prima de riesgo profesional, Clase V — 5.67% (construcción, maquinaria, minería).</summary>
    [Required]
    [Range(0, 100)]
    public decimal CssRiskRateHigh { get; set; }

    // ========== TOPES CSS (según años cotizados y salario promedio) ==========

    /// <summary>
    /// Tope estándar de base de cotización CSS (B/. 1,500)
    /// </summary>
    [Required]
    [Range(0, double.MaxValue)]
    public decimal CssMaxContributionBaseStandard { get; set; }

    /// <summary>
    /// Tope intermedio de base de cotización CSS (B/. 2,000)
    /// Requiere 25+ años cotizados y promedio salarial >= 2,000
    /// </summary>
    [Required]
    [Range(0, double.MaxValue)]
    public decimal CssMaxContributionBaseIntermediate { get; set; }

    /// <summary>
    /// Tope alto de base de cotización CSS (B/. 2,500)
    /// Requiere 30+ años cotizados y promedio salarial >= 2,500
    /// </summary>
    [Required]
    [Range(0, double.MaxValue)]
    public decimal CssMaxContributionBaseHigh { get; set; }

    /// <summary>
    /// Años mínimos cotizados para tope intermedio (25)
    /// </summary>
    [Required]
    [Range(0, int.MaxValue)]
    public int CssIntermediateMinYears { get; set; }

    /// <summary>
    /// Salario promedio mínimo para tope intermedio (B/. 2,000)
    /// </summary>
    [Required]
    [Range(0, double.MaxValue)]
    public decimal CssIntermediateMinAvgSalary { get; set; }

    /// <summary>
    /// Años mínimos cotizados para tope alto (30)
    /// </summary>
    [Required]
    [Range(0, int.MaxValue)]
    public int CssHighMinYears { get; set; }

    /// <summary>
    /// Salario promedio mínimo para tope alto (B/. 2,500)
    /// </summary>
    [Required]
    [Range(0, double.MaxValue)]
    public decimal CssHighMinAvgSalary { get; set; }

    // ========== TASAS SEGURO EDUCATIVO ==========

    /// <summary>
    /// Tasa Seguro Educativo del empleado (1.25%)
    /// IMPORTANTE: Seguro Educativo NO tiene tope máximo
    /// </summary>
    [Required]
    [Range(0, 100)]
    public decimal EducationalInsuranceEmployeeRate { get; set; }

    /// <summary>
    /// Tasa Seguro Educativo del empleador (1.50%)
    /// IMPORTANTE: Seguro Educativo NO tiene tope máximo
    /// </summary>
    [Required]
    [Range(0, 100)]
    public decimal EducationalInsuranceEmployerRate { get; set; }

    // ========== DEDUCCIONES ISR ==========

    /// <summary>
    /// Monto de deducción por dependiente para ISR (B/. 800)
    /// </summary>
    [Required]
    [Range(0, double.MaxValue)]
    public decimal DependentDeductionAmount { get; set; }

    /// <summary>
    /// Número máximo de dependientes permitidos para deducción ISR (3)
    /// </summary>
    [Required]
    [Range(0, int.MaxValue)]
    public int MaxDependents { get; set; }

    // ========== SALARIO MÍNIMO LEGAL ==========

    /// <summary>
    /// Salario mínimo mensual legal vigente (para protección de deducciones)
    /// </summary>
    [Range(0, double.MaxValue)]
    public decimal SalarioMinimoLegal { get; set; } = 700.00m;

    /// <summary>
    /// Descripción de la actividad económica del tenant (para determinar salario mínimo aplicable)
    /// </summary>
    [MaxLength(300)]
    public string? ActividadEconomica { get; set; }

    /// <summary>
    /// Regla de la empresa: si el décimo tercer mes lleva Seguro Educativo
    /// (1.25 % empleado / 1.50 % patrono). Sí por defecto; hay empresas que no lo
    /// cobran sobre el décimo y la planilla debe reproducir su práctica.
    /// </summary>
    public bool DecimoConSeguroEducativo { get; set; } = true;

    /// <summary>
    /// Indica si esta configuración está activa
    /// </summary>
    [Required]
    public bool IsActive { get; set; } = true;

    // ========== CAMPOS DE AUDITORÍA ==========

    /// <summary>
    /// Fecha de creación del registro
    /// </summary>
    [Required]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Fecha de última actualización del registro
    /// </summary>
    public DateTime? UpdatedAt { get; set; }

    // Navigation property
    public virtual Tenant? Tenant { get; set; }
}
