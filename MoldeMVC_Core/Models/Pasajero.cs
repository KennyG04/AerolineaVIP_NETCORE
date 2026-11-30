using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Pasajero
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("tipoDocumento")]
    public TipoDocumentoEmb TipoDocumento { get; set; } = new();

    [BsonElement("numeroDocumento")]
    public string NumeroDocumento { get; set; } = string.Empty;

    [BsonElement("nombres")]
    public string Nombres { get; set; } = string.Empty;

    [BsonElement("apellidos")]
    public string Apellidos { get; set; } = string.Empty;

    [BsonElement("fechaNacimiento")]
    public DateTime? FechaNacimiento { get; set; }

    [BsonElement("correo")]
    public string? Correo { get; set; }

    [BsonElement("telefono")]
    public string? Telefono { get; set; }

    [BsonElement("fechaRegistro")]
    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public partial class TipoDocumentoEmb
{
    [BsonElement("codigo")]
    public string Codigo { get; set; } = "CEDULA";

    [BsonElement("descripcion")]
    public string Descripcion { get; set; } = "Cédula de identidad";
}
