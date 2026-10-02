using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using ArcangelPos.Models;

namespace ArcangelPos.Services
{
    public class ClientService
    {
        private readonly DatabaseConnection _db;

        public ClientService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<IEnumerable<Client>> GetAllClientsAsync()
        {
            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Client>("SELECT * FROM clients ORDER BY id ASC");
        }

        public async Task<IEnumerable<Client>> SearchClientsAsync(string term)
        {
            using var connection = _db.CreateConnection();
            string sql = "SELECT * FROM clients WHERE nombres LIKE @Term OR documento LIKE @Term";
            return await connection.QueryAsync<Client>(sql, new { Term = $"%{term}%" });
        }

        public async Task<bool> SaveClientAsync(Client client)
        {
            using var connection = _db.CreateConnection();
            string sql;
            if (client.Id == 0)
            {
                sql = @"INSERT INTO clients (documento, nombres, telefono, correo, direccion, created_at, updated_at) 
                        VALUES (@Documento, @Nombres, @Telefono, @Correo, @Direccion, NOW(), NOW())";
            }
            else
            {
                sql = @"UPDATE clients SET documento = @Documento, nombres = @Nombres, telefono = @Telefono, 
                        correo = @Correo, direccion = @Direccion, updated_at = NOW() WHERE id = @Id";
            }
            int rows = await connection.ExecuteAsync(sql, client);
            return rows > 0;
        }
    }
}
