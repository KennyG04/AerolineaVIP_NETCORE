using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[ModelMetadataType(typeof(VueloMetadata))]
public partial class Vuelo
{
    [BsonIgnore]
    public string CodigoVuelo => $"AVP-{IdSql:D4}";

    [BsonIgnore]
    public string RutaCorta => $"{Ruta?.Origen?.CodigoIATA} → {Ruta?.Destino?.CodigoIATA}";

    [BsonIgnore]
    public string RutaCompleta => $"{Ruta?.Origen?.Localidad} ({Ruta?.Origen?.CodigoIATA}) → {Ruta?.Destino?.Localidad} ({Ruta?.Destino?.CodigoIATA})";

    [BsonIgnore]
    public string HorarioCorto => Frecuencia == null
        ? "--:--"
        : $"{Frecuencia.HoraSalida[..Math.Min(5, Frecuencia.HoraSalida.Length)]} - {Frecuencia.HoraLlegada[..Math.Min(5, Frecuencia.HoraLlegada.Length)]}";

    [BsonIgnore]
    public int CapacidadTotal => Aeronave?.CapacidadAsientos ?? Models.Aeronave.CapacidadMaximaPermitida;

    [BsonIgnore]
    public string EstadoBadgeClass => Estado switch
    {
        "PROGRAMADO" => "bg-primary",
        "CONFIRMADO" => "bg-success",
        "COMPLETADO" => "bg-secondary",
        "CANCELADO" => "bg-danger",
        _ => "bg-dark"
    };

    [BsonIgnore]
    public bool EsComercializable => Estado is "PROGRAMADO" or "CONFIRMADO";
}

public class VueloMetadata
{
    [Display(Name = "ID")]
    public int IdSql { get; set; }

    [Required(ErrorMessage = "La fecha de operación es obligatoria.")]
    [DataType(DataType.Date)]
    [Display(Name = "Fecha de Operación")]
    public DateTime FechaOperacion { get; set; }

    [Required(ErrorMessage = "El estado del vuelo es obligatorio.")]
    [Display(Name = "Estado")]
    public string Estado { get; set; } = "PROGRAMADO";
}
