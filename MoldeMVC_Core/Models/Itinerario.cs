using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Itinerario
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("referencia")]
    public string Referencia { get; set; } = string.Empty;

    [BsonElement("nombre")]
    public string Nombre { get; set; } = string.Empty;

    [BsonElement("estado")]
    public string Estado { get; set; } = "ACTIVO";

    [BsonElement("tramos")]
    public List<TramoItinerario> Tramos { get; set; } = new();
}

[BsonIgnoreExtraElements]
public partial class TramoItinerario
{
    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("orden")]
    public int Orden { get; set; }

    [BsonElement("vueloId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string VueloId { get; set; } = string.Empty;
}
