using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[ModelMetadataType(typeof(AeronaveMetadata))]
public partial class Aeronave
{
    public const int CapacidadMaximaPermitida = 7;

    [BsonIgnore]
    public string DescripcionCompleta => $"{Matricula} - {Modelo?.Fabricante} {Modelo?.Nombre} ({Modelo?.CapacidadAsientos} asientos)";

    [BsonIgnore]
    public string EstadoBadgeClass => Estado == "DISPONIBLE" ? "bg-success" : "bg-danger";

    public static List<Asiento> CrearAsientosEstandarPhenom300E() => new()
    {
        new Asiento { NumeroAsiento = 1, Codigo = "1D", Fila = 1, Lado = "D", Ubicacion = "Fila 1, lado derecho, ventanilla (junto a la cabina de mando)" },
        new Asiento { NumeroAsiento = 2, Codigo = "2D", Fila = 2, Lado = "D", Ubicacion = "Fila 2, lado derecho, ventanilla" },
        new Asiento { NumeroAsiento = 3, Codigo = "2I", Fila = 2, Lado = "I", Ubicacion = "Fila 2, lado izquierdo, ventanilla (después de la puerta)" },
        new Asiento { NumeroAsiento = 4, Codigo = "3D", Fila = 3, Lado = "D", Ubicacion = "Fila 3, lado derecho, ventanilla" },
        new Asiento { NumeroAsiento = 5, Codigo = "3I", Fila = 3, Lado = "I", Ubicacion = "Fila 3, lado izquierdo, ventanilla" },
        new Asiento { NumeroAsiento = 6, Codigo = "4D", Fila = 4, Lado = "D", Ubicacion = "Fila 4, lado derecho, ventanilla (junto al baño)" },
        new Asiento { NumeroAsiento = 7, Codigo = "4I", Fila = 4, Lado = "I", Ubicacion = "Fila 4, lado izquierdo, ventanilla" }
    };
}

public class AeronaveMetadata
{
    [Display(Name = "ID")]
    public int IdSql { get; set; }

    [Required(ErrorMessage = "La matrícula es obligatoria.")]
    [StringLength(20, ErrorMessage = "La matrícula no puede superar los 20 caracteres.")]
    [Display(Name = "Matrícula")]
    public string Matricula { get; set; } = string.Empty;

    [Required(ErrorMessage = "El estado de la aeronave es obligatorio.")]
    [Display(Name = "Estado")]
    public string Estado { get; set; } = "DISPONIBLE";
}

[ModelMetadataType(typeof(ModeloAeronaveMetadata))]
public partial class ModeloAeronave { }

public class ModeloAeronaveMetadata
{
    [Required(ErrorMessage = "El fabricante es obligatorio.")]
    [Display(Name = "Fabricante")]
    public string Fabricante { get; set; } = "Embraer";

    [Required(ErrorMessage = "El nombre del modelo es obligatorio.")]
    [Display(Name = "Modelo")]
    public string Nombre { get; set; } = "Phenom 300E";

    [Required(ErrorMessage = "La capacidad de asientos es obligatoria.")]
    [Range(1, 7, ErrorMessage = "La capacidad máxima estricta de la flota VIP es de 7 asientos.")]
    [Display(Name = "Capacidad de Asientos (máx. 7)")]
    public int CapacidadAsientos { get; set; } = 7;
}
