using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class ReservaPasajeroVuelo
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("reservaId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string ReservaId { get; set; } = string.Empty;

    [BsonElement("pasajeroId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string PasajeroId { get; set; } = string.Empty;

    [BsonElement("vueloId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string VueloId { get; set; } = string.Empty;

    [BsonElement("numeroAsiento")]
    public int NumeroAsiento { get; set; }

    [BsonElement("importeTramo")]
    [BsonRepresentation(BsonType.Double)]
    public decimal ImporteTramo { get; set; }

    [BsonElement("estado")]
    public string Estado { get; set; } = "PENDIENTE";

    [BsonElement("fechaAsignacion")]
    public DateTime FechaAsignacion { get; set; } = DateTime.UtcNow;

    [BsonElement("checkIn")]
    public CheckIn? CheckIn { get; set; }
}

[BsonIgnoreExtraElements]
public partial class CheckIn
{
    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("fechaRegistro")]
    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;

    [BsonElement("estado")]
    public string Estado { get; set; } = "COMPLETADO";
}
