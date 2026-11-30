using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Reserva
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("codigoReserva")]
    public string? CodigoReserva { get; set; }

    [BsonElement("usuarioId")]
    public string UsuarioId { get; set; } = string.Empty;

    [BsonElement("fechaCreacion")]
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    [BsonElement("fechaExpiracion")]
    public DateTime? FechaExpiracion { get; set; }

    [BsonElement("estado")]
    public string Estado { get; set; } = "PENDIENTE";
}
