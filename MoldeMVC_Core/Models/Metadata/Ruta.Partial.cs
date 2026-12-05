using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[ModelMetadataType(typeof(RutaMetadata))]
public partial class Ruta
{
    [BsonIgnore]
    public string DescripcionRuta => $"{Origen?.CodigoIATA} ({Origen?.Localidad}) → {Destino?.CodigoIATA} ({Destino?.Localidad})";

    [BsonIgnore]
    public string DiasOperacionResumen => Frecuencias.Count == 0
        ? "Sin frecuencias"
        : string.Join(", ", Frecuencias
            .Where(f => f.Activa)
            .Select(f => f.DiaSemana)
            .Distinct()
            .OrderBy(d => d)
            .Select(Frecuencia.ObtenerNombreDia));
}

public class RutaMetadata
{
    [Display(Name = "ID")]
    public int IdSql { get; set; }

    [Required(ErrorMessage = "La tarifa referencial es obligatoria.")]
    [Range(1, 50000, ErrorMessage = "La tarifa debe ser mayor a 0.")]
    [Display(Name = "Tarifa Referencial (USD)")]
    [DataType(DataType.Currency)]
    public decimal TarifaReferencial { get; set; }

    [Display(Name = "Activa")]
    public bool Activa { get; set; }
}

[ModelMetadataType(typeof(FrecuenciaMetadata))]
public partial class Frecuencia
{
    [BsonIgnore]
    public string DiaSemanaNombre => ObtenerNombreDia(DiaSemana);

    [BsonIgnore]
    public string HorarioResumen => $"{HoraSalida[..Math.Min(5, HoraSalida.Length)]} - {HoraLlegada[..Math.Min(5, HoraLlegada.Length)]}";

    public static string ObtenerNombreDia(int diaSemana) => diaSemana switch
    {
        1 => "Lunes",
        2 => "Martes",
        3 => "Miércoles",
        4 => "Jueves",
        5 => "Viernes",
        6 => "Sábado",
        7 => "Domingo",
        _ => "Desconocido"
    };

    public static int ConvertirDayOfWeek(DayOfWeek day) => day == DayOfWeek.Sunday ? 7 : (int)day;
}

public class FrecuenciaMetadata
{
    [Range(1, 7, ErrorMessage = "El día de semana debe estar entre 1 (Lunes) y 7 (Domingo).")]
    [Display(Name = "Día de la Semana")]
    public int DiaSemana { get; set; }

    [Required(ErrorMessage = "La hora de salida es obligatoria.")]
    [Display(Name = "Hora de Salida")]
    public string HoraSalida { get; set; } = string.Empty;

    [Required(ErrorMessage = "La hora de llegada es obligatoria.")]
    [Display(Name = "Hora de Llegada")]
    public string HoraLlegada { get; set; } = string.Empty;
}
