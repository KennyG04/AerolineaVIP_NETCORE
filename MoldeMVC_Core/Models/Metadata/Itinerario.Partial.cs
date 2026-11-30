using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[ModelMetadataType(typeof(ItinerarioMetadata))]
public partial class Itinerario
{
    [BsonIgnore]
    public int CantidadTramos => Tramos?.Count ?? 0;

    [BsonIgnore]
    public string EstadoBadgeClass => Estado == "ACTIVO" ? "bg-success" : "bg-secondary";
}

public class ItinerarioMetadata
{
    [Display(Name = "ID")]
    public int IdSql { get; set; }

    [Required(ErrorMessage = "La referencia del itinerario es obligatoria.")]
    [StringLength(30, ErrorMessage = "La referencia no puede superar los 30 caracteres.")]
    [Display(Name = "Referencia")]
    public string Referencia { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre del itinerario es obligatorio.")]
    [StringLength(200, ErrorMessage = "El nombre no puede superar los 200 caracteres.")]
    [Display(Name = "Nombre del Itinerario")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El estado es obligatorio.")]
    [Display(Name = "Estado")]
    public string Estado { get; set; } = "ACTIVO";
}
