using Microsoft.Extensions.Configuration;
using MoldeMVC_Core.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Data;

/// <summary>
/// Contexto de acceso a MongoDB para todas las entidades operacionales de Aerolínea VIP.
/// Utiliza exclusivamente el driver oficial MongoDB.Driver con operaciones 100 % asíncronas.
/// </summary>
public class MongoDbContext
{
    private readonly IMongoDatabase _database;

    public MongoDbContext(IConfiguration configuration)
    {
        var connectionString = configuration["MongoDbSettings:ConnectionString"]
            ?? "mongodb://localhost:27017";
        var databaseName = configuration["MongoDbSettings:DatabaseName"]
            ?? "AerolineaVIP_MongoBD";

        var client = new MongoClient(connectionString);
        _database = client.GetDatabase(databaseName);
    }

    public IMongoDatabase Database => _database;

    public IMongoCollection<Catalogo> Catalogos => _database.GetCollection<Catalogo>("catalogos");
    public IMongoCollection<Aeropuerto> Aeropuertos => _database.GetCollection<Aeropuerto>("aeropuertos");
    public IMongoCollection<Ruta> Rutas => _database.GetCollection<Ruta>("rutas");
    public IMongoCollection<Aeronave> Aeronaves => _database.GetCollection<Aeronave>("aeronaves");
    public IMongoCollection<Vuelo> Vuelos => _database.GetCollection<Vuelo>("vuelos");
    public IMongoCollection<Pasajero> Pasajeros => _database.GetCollection<Pasajero>("pasajeros");
    public IMongoCollection<Itinerario> Itinerarios => _database.GetCollection<Itinerario>("itinerarios");
    public IMongoCollection<Reserva> Reservas => _database.GetCollection<Reserva>("reservas");
    public IMongoCollection<ReservaPasajeroVuelo> Asignaciones => _database.GetCollection<ReservaPasajeroVuelo>("asignaciones");
    public IMongoCollection<Compra> Compras => _database.GetCollection<Compra>("compras");
    public IMongoCollection<DatosEmisor> DatosEmisor => _database.GetCollection<DatosEmisor>("datosEmisor");

    /// <summary>
    /// Obtiene de forma asíncrona el siguiente identificador secuencial idSql para respetar el índice único de cada colección.
    /// </summary>
    public async Task<int> GetNextIdSqlAsync(string collectionName)
    {
        var collection = _database.GetCollection<BsonDocument>(collectionName);
        var sort = Builders<BsonDocument>.Sort.Descending("idSql");
        var projection = Builders<BsonDocument>.Projection.Include("idSql");

        var latest = await collection
            .Find(FilterDefinition<BsonDocument>.Empty)
            .Sort(sort)
            .Project(projection)
            .Limit(1)
            .FirstOrDefaultAsync();

        if (latest == null || !latest.Contains("idSql") || latest["idSql"].IsBsonNull)
        {
            return 1;
        }

        return latest["idSql"].ToInt32() + 1;
    }

    /// <summary>
    /// Genera de forma asíncrona el siguiente idSql para subdocumentos embebidos en arreglos (pagos, comprobantes, frecuencias, tramos).
    /// </summary>
    public async Task<int> GetNextSubdocumentIdAsync(string collectionName, string arrayFieldName)
    {
        var collection = _database.GetCollection<BsonDocument>(collectionName);
        var pipeline = new[]
        {
            new BsonDocument("$unwind", $"${arrayFieldName}"),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "maxId", new BsonDocument("$max", $"${arrayFieldName}.idSql") }
            })
        };

        var result = await collection.Aggregate<BsonDocument>(pipeline).FirstOrDefaultAsync();
        if (result == null || !result.Contains("maxId") || result["maxId"].IsBsonNull)
        {
            return 1;
        }

        return result["maxId"].ToInt32() + 1;
    }

    /// <summary>
    /// Genera de forma asíncrona el siguiente idSql para el subdocumento embebido checkIn dentro de asignaciones.
    /// </summary>
    public async Task<int> GetNextCheckInIdAsync()
    {
        var collection = _database.GetCollection<BsonDocument>("asignaciones");
        var filter = Builders<BsonDocument>.Filter.Ne("checkIn", BsonNull.Value);
        var sort = Builders<BsonDocument>.Sort.Descending("checkIn.idSql");
        var projection = Builders<BsonDocument>.Projection.Include("checkIn.idSql");

        var latest = await collection
            .Find(filter)
            .Sort(sort)
            .Project(projection)
            .Limit(1)
            .FirstOrDefaultAsync();

        if (latest == null || !latest.Contains("checkIn") || latest["checkIn"].IsBsonNull)
        {
            return 1;
        }

        var checkInDoc = latest["checkIn"].AsBsonDocument;
        return checkInDoc.Contains("idSql") && !checkInDoc["idSql"].IsBsonNull
            ? checkInDoc["idSql"].ToInt32() + 1
            : 1;
    }
}
