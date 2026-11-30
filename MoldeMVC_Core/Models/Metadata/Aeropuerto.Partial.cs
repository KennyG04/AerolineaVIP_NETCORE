using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[ModelMetadataType(typeof(AeropuertoMetadata))]
public partial class Aeropuerto
{
    [BsonIgnore]
    public string EtiquetaCompleta => $"{CodigoIATA} - {Localidad} ({Nombre})";
}

public class AeropuertoMetadata
{
    [Display(Name = "ID")]
    public int IdSql { get; set; }

    [Required(ErrorMessage = "El código IATA es obligatorio.")]
    [StringLength(3, MinimumLength = 3, ErrorMessage = "El código IATA debe tener exactamente 3 letras.")]
    [Display(Name = "Código IATA")]
    public string CodigoIATA { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre del aeropuerto es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres.")]
    [Display(Name = "Nombre del Aeropuerto")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "La localidad es obligatoria.")]
    [StringLength(80, ErrorMessage = "La localidad no puede superar los 80 caracteres.")]
    [Display(Name = "Localidad / Ciudad")]
    public string Localidad { get; set; } = string.Empty;

    [Display(Name = "Activo")]
    public bool Activo { get; set; }
}
