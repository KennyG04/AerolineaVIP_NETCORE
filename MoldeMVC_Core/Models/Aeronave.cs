using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models;

[BsonIgnoreExtraElements]
public partial class Aeronave
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("idSql")]
    public int IdSql { get; set; }

    [BsonElement("matricula")]
    public string Matricula { get; set; } = string.Empty;

    [BsonElement("estado")]
    public string Estado { get; set; } = "DISPONIBLE";

    [BsonElement("modelo")]
    public ModeloAeronave Modelo { get; set; } = new();

    [BsonElement("asientos")]
    public List<Asiento> Asientos { get; set; } = new();
}

[BsonIgnoreExtraElements]
public partial class ModeloAeronave
{
    [BsonElement("idSql")]
    public int IdSql { get; set; } = 1;

    [BsonElement("fabricante")]
    public string Fabricante { get; set; } = "Embraer";

    [BsonElement("nombre")]
    public string Nombre { get; set; } = "Phenom 300E";

    [BsonElement("capacidadAsientos")]
    public int CapacidadAsientos { get; set; } = 7;
}

[BsonIgnoreExtraElements]
public partial class Asiento
{
    [BsonElement("numeroAsiento")]
    public int NumeroAsiento { get; set; }

    [BsonElement("codigo")]
    public string Codigo { get; set; } = string.Empty;

    [BsonElement("fila")]
    public int Fila { get; set; }

    [BsonElement("lado")]
    public string Lado { get; set; } = string.Empty;

    [BsonElement("ubicacion")]
    public string Ubicacion { get; set; } = string.Empty;
}
