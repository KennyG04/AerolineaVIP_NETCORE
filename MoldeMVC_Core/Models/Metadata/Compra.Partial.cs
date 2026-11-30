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

    [Display(Name = "Fecha de Compra")]
    public DateTime FechaCompra { get; set; }

    [Display(Name = "Importe Total")]
    [DataType(DataType.Currency)]
    public decimal Importe { get; set; }

    [Display(Name = "Moneda")]
    public string Moneda { get; set; } = "USD";

    [Display(Name = "Estado")]
    public string Estado { get; set; } = "PENDIENTE";
}
