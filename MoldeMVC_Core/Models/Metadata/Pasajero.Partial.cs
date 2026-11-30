using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[ModelMetadataType(typeof(PasajeroMetadata))]
public partial class Pasajero
{
    [BsonIgnore]
    public string NombreCompleto => $"{Nombres} {Apellidos}".Trim();

    [BsonIgnore]
    public string DocumentoFormateado => $"{TipoDocumento?.Codigo}: {NumeroDocumento}";
}

public class PasajeroMetadata
{
    [Display(Name = "ID")]
    public int IdSql { get; set; }

    [Required(ErrorMessage = "El número de documento es obligatorio.")]
    [StringLength(30, MinimumLength = 5, ErrorMessage = "El número de documento debe tener entre 5 y 30 caracteres.")]
    [Display(Name = "Número de Documento")]
    public string NumeroDocumento { get; set; } = string.Empty;

    [Required(ErrorMessage = "Los nombres son obligatorios.")]
    [StringLength(100, ErrorMessage = "Los nombres no pueden superar los 100 caracteres.")]
    [Display(Name = "Nombres")]
    public string Nombres { get; set; } = string.Empty;

    [Required(ErrorMessage = "Los apellidos son obligatorios.")]
    [StringLength(100, ErrorMessage = "Los apellidos no pueden superar los 100 caracteres.")]
    [Display(Name = "Apellidos")]
    public string Apellidos { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    [Display(Name = "Fecha de Nacimiento")]
    public DateTime? FechaNacimiento { get; set; }

    [EmailAddress(ErrorMessage = "Ingrese un correo electrónico válido.")]
    [Display(Name = "Correo Electrónico")]
    public string? Correo { get; set; }

    [Phone(ErrorMessage = "Ingrese un número de teléfono válido.")]
    [Display(Name = "Teléfono")]
    public string? Telefono { get; set; }

    [Display(Name = "Fecha de Registro")]
    public DateTime FechaRegistro { get; set; }
}
