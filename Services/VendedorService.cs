using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public class VendedorService
    {
        private readonly DatabaseConnection _db;

        public VendedorService()
        {
            _db = new DatabaseConnection();
            // Comisiones globales
        }

        public async Task<IEnumerable<Vendedor>> GetAll()
        {
            using (var connection = _db.CreateConnection())
            {
                return await connection.QueryAsync<Vendedor>("SELECT id, nombre, activo FROM vendedores ORDER BY nombre");
            }
        }

        public async Task<IEnumerable<Vendedor>> GetActive()
        {
            using (var connection = _db.CreateConnection())
            {
                return await connection.QueryAsync<Vendedor>("SELECT id, nombre, activo FROM vendedores WHERE activo = 1 ORDER BY nombre");
            }
        }

        public async Task<bool> Create(Vendedor v)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = "INSERT INTO vendedores (nombre, activo, created_at, updated_at) VALUES (@Nombre, @Activo, NOW(), NOW())";
                int rows = await connection.ExecuteAsync(sql, v);
                return rows > 0;
            }
        }

        public async Task<bool> Update(Vendedor v)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = "UPDATE vendedores SET nombre = @Nombre, activo = @Activo, updated_at = NOW() WHERE id = @Id";
                int rows = await connection.ExecuteAsync(sql, v);
                return rows > 0;
            }
        }
    }
}
