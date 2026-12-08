using System;

namespace WafflesPos.Models
{
    public class Role
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string GuardName { get; set; }
    }

    public class Permission
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string GuardName { get; set; }
        public bool IsAssigned { get; set; } // UI helper
    }
}
