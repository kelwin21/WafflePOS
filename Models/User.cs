using System;
using System.Collections.Generic;

namespace ArcangelPos.Models
{
    public class User
    {
        public int Id { get; set; }
        public string UserName { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Password { get; set; } // Hashed in DB
        public int? RoleId { get; set; }
        public string Role { get; set; }
        public List<string> Permissions { get; set; } = new List<string>();
        
        // Helper to check permissions
        public bool HasPermission(string permission) => 
            Role == "Admin" || Permissions.Contains(permission);
    }
}
