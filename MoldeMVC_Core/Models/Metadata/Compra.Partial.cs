using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[ModelMetadataType(typeof(CompraMetadata))]
public partial class Compra
{
    [BsonIgnore]
    public string EstadoBadgeClass => Estado switch
    {
        "PAGADA" => "bg-success",
        "PENDIENTE" => "bg-warning text-dark",
        "ANULADA" => "bg-danger",
        _ => "bg-secondary"
    };

    [BsonIgnore]
    public Pago? PagoAprobado => Pagos?.LastOrDefault(p => p.Estado == "APROBADO");

    [BsonIgnore]
    public Pago? UltimoPago => Pagos?.OrderByDescending(p => p.FechaPago).FirstOrDefault();
}

public class CompraMetadata
{
    [Display(Name = "ID")]
    public int IdSql { get; set; }

    [Required(ErrorMessage = "La reserva asociada es obligatoria.")]
    public string ReservaId { get; set; } = string.Empty;

    [Display(Name = "Fecha de Compra")]
    public DateTime FechaCompra { get; set; }

    [Range(0.01, 500000, ErrorMessage = "El importe debe ser mayor a 0.")]
    [Display(Name = "Importe Total")]
    [DataType(DataType.Currency)]
    public decimal Importe { get; set; }

    [Required(ErrorMessage = "La moneda es obligatoria.")]
    [StringLength(3, MinimumLength = 3, ErrorMessage = "La moneda debe ser un código ISO de 3 letras (ej. USD).")]
    [Display(Name = "Moneda")]
    public string Moneda { get; set; } = "USD";

    [Required(ErrorMessage = "El estado de la compra es obligatorio.")]
    [Display(Name = "Estado")]
    public string Estado { get; set; } = "PENDIENTE";

    [Required(ErrorMessage = "La clave de idempotencia es obligatoria.")]
    public string ClaveIdempotencia { get; set; } = string.Empty;
}

[ModelMetadataType(typeof(PagoMetadata))]
public partial class Pago { }

public class PagoMetadata
{
    [Range(0.01, 500000, ErrorMessage = "El importe del pago debe ser mayor a 0.")]
    public decimal Importe { get; set; }

    [Required(ErrorMessage = "El método de pago es obligatorio.")]
    public string MetodoPago { get; set; } = string.Empty;

    [Required(ErrorMessage = "La marca de tarjeta es obligatoria.")]
    public string MarcaTarjeta { get; set; } = string.Empty;

    [Required(ErrorMessage = "Los últimos 4 dígitos son obligatorios.")]
    [StringLength(4, MinimumLength = 4, ErrorMessage = "Debe contener exactamente 4 dígitos.")]
    public string UltimosCuatroDigitos { get; set; } = string.Empty;
}
