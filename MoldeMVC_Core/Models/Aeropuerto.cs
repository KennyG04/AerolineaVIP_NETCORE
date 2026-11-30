using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Aeropuerto
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("codigoIATA")]
    public string CodigoIATA { get; set; } = string.Empty;

    [BsonElement("nombre")]
    public string Nombre { get; set; } = string.Empty;

    [BsonElement("localidad")]
    public string Localidad { get; set; } = string.Empty;

    [BsonElement("activo")]
    public bool Activo { get; set; } = true;
}

[BsonIgnoreExtraElements]
public partial class AeropuertoResumen
{
    [BsonElement("aeropuertoId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string AeropuertoId { get; set; } = string.Empty;

    [BsonElement("codigoIATA")]
    public string CodigoIATA { get; set; } = string.Empty;

    [BsonElement("nombre")]
    public string Nombre { get; set; } = string.Empty;

    [BsonElement("localidad")]
    public string Localidad { get; set; } = string.Empty;
}
