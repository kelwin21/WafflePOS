using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ArcangelPos.Models;

namespace ArcangelPos.Services
{
    public static class InventoryPersistenceService
    {
        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ArcangelPos", "pending_inventory.json");

        public static void SavePendingLoad(List<StockDetailModel> items)
        {
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string json = JsonSerializer.Serialize(items);
                File.WriteAllText(FilePath, json);
            }
            catch { }
        }

        public static List<StockDetailModel> LoadPendingLoad()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    return JsonSerializer.Deserialize<List<StockDetailModel>>(json);
                }
            }
            catch { }
            return null;
        }

        public static void ClearPendingLoad()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch { }
        }

        public static bool HasPendingLoad()
        {
            return File.Exists(FilePath);
        }
    }
}
