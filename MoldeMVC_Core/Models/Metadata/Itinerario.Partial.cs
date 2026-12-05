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

[ModelMetadataType(typeof(TramoItinerarioMetadata))]
public partial class TramoItinerario { }

public class TramoItinerarioMetadata
{
    [Range(1, 10, ErrorMessage = "El orden del tramo debe estar entre 1 y 10.")]
    public int Orden { get; set; }

    [Required(ErrorMessage = "Debe seleccionar un vuelo para el tramo.")]
    public string VueloId { get; set; } = string.Empty;
}
