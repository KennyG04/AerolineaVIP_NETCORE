using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Catalogo
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("tipo")]
    public string Tipo { get; set; } = string.Empty;

    [BsonElement("codigo")]
    public string Codigo { get; set; } = string.Empty;

    [BsonElement("descripcion")]
    public string Descripcion { get; set; } = string.Empty;

    [BsonElement("ocupaInventario")]
    [BsonIgnoreIfNull]
    public bool? OcupaInventario { get; set; }

    [BsonElement("estadoVisual")]
    [BsonIgnoreIfNull]
    public string? EstadoVisual { get; set; }

    [BsonElement("activo")]
    [BsonIgnoreIfNull]
    public bool? Activo { get; set; }

    [BsonElement("activa")]
    [BsonIgnoreIfNull]
    public bool? Activa { get; set; }

    [BsonElement("longitudNumero")]
    [BsonIgnoreIfNull]
    public int? LongitudNumero { get; set; }

    [BsonElement("longitudCodigoSeguridad")]
    [BsonIgnoreIfNull]
    public int? LongitudCodigoSeguridad { get; set; }

    [BsonElement("prefijosReferencia")]
    [BsonIgnoreIfNull]
    public string? PrefijosReferencia { get; set; }

    [BsonElement("rutaLogo")]
    [BsonIgnoreIfNull]
    public string? RutaLogo { get; set; }
}
