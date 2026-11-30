using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Vuelo
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("fechaOperacion")]
    public DateTime FechaOperacion { get; set; }

    [BsonElement("estado")]
    public string Estado { get; set; } = "PROGRAMADO";

    [BsonElement("ruta")]
    public RutaResumenVuelo Ruta { get; set; } = new();

    [BsonElement("frecuencia")]
    public FrecuenciaResumenVuelo Frecuencia { get; set; } = new();

    [BsonElement("aeronave")]
    public AeronaveResumenVuelo? Aeronave { get; set; }
}

[BsonIgnoreExtraElements]
public partial class RutaResumenVuelo
{
    [BsonElement("rutaId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string RutaId { get; set; } = string.Empty;

    [BsonElement("tarifaReferencial")]
    [BsonRepresentation(BsonType.Double)]
    public decimal TarifaReferencial { get; set; }

    [BsonElement("origen")]
    public AeropuertoResumen Origen { get; set; } = new();

    [BsonElement("destino")]
    public AeropuertoResumen Destino { get; set; } = new();
}

[BsonIgnoreExtraElements]
public partial class FrecuenciaResumenVuelo
{
    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("diaSemana")]
    public int DiaSemana { get; set; }

    [BsonElement("horaSalida")]
    public string HoraSalida { get; set; } = "09:00:00";

    [BsonElement("horaLlegada")]
    public string HoraLlegada { get; set; } = "10:00:00";
}

[BsonIgnoreExtraElements]
public partial class AeronaveResumenVuelo
{
    [BsonElement("aeronaveId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string AeronaveId { get; set; } = string.Empty;

    [BsonElement("matricula")]
    public string Matricula { get; set; } = string.Empty;

    [BsonElement("modelo")]
    public string Modelo { get; set; } = string.Empty;

    [BsonElement("fabricante")]
    public string Fabricante { get; set; } = string.Empty;

    [BsonElement("capacidadAsientos")]
    public int CapacidadAsientos { get; set; } = 7;
}
