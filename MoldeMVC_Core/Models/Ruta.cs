using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Ruta
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("origen")]
    public AeropuertoResumen Origen { get; set; } = new();

    [BsonElement("destino")]
    public AeropuertoResumen Destino { get; set; } = new();

    [BsonElement("tarifaReferencial")]
    [BsonRepresentation(BsonType.Double)]
    public decimal TarifaReferencial { get; set; }

    [BsonElement("activa")]
    public bool Activa { get; set; } = true;

    [BsonElement("frecuencias")]
    public List<Frecuencia> Frecuencias { get; set; } = new();
}

[BsonIgnoreExtraElements]
public partial class Frecuencia
{
    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("diaSemana")]
    public int DiaSemana { get; set; }

    [BsonElement("horaSalida")]
    public string HoraSalida { get; set; } = "09:00:00";

    [BsonElement("horaLlegada")]
    public string HoraLlegada { get; set; } = "10:00:00";

    [BsonElement("activa")]
    public bool Activa { get; set; } = true;
}
