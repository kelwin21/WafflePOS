using System;

namespace ArcangelPos.Models
{
    public class Client
    {
        public ulong Id { get; set; }
        public string Documento { get; set; }
        public string Nombres { get; set; }
        public string Telefono { get; set; }
        public string Correo { get; set; }
        public string Direccion { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public override string ToString() => $"{Documento} - {Nombres}";
    }
}
