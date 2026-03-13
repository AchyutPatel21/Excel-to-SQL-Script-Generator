using ExcelHighlight;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Text;
using System.IO;
using System.Linq;
using System.Configuration;

namespace ExcelSQL
{
    internal class Program
    {
        static void Main(string[] args)
        {
            string excelPath = ConfigurationManager.AppSettings["ExcelPath"];
            string identifierMapping = ConfigurationManager.AppSettings["IdentifierColumns"];
            string tableName = ConfigurationManager.AppSettings["TableName"] ?? "dbo.ZINIBPT_MATERIAL";
            
            // Extract only the Excel column names for the library
            string excelColumns = string.Join(",", identifierMapping.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                                                   .Select(s => s.Split(':')[0].Trim()));

            Console.WriteLine("Extracting highlighted rows...");
            
            try 
            {
                var rows = ExcelHelper.GetHighlightedRows(excelPath, excelColumns);
                Console.WriteLine($"Found {rows.Count} rows with updates.");
                
                if (rows.Count > 0)
                {
                    GenerateSqlScript(rows, identifierMapping, tableName);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }

            Console.WriteLine("Process Completed. Press any key to exit.");
            Console.ReadLine();
        }

        static void GenerateSqlScript(List<HighlightUpdate> rows, string identifierMapping, string tableName)
        {
            StringBuilder sb = new StringBuilder();
            int updateCount = 0;

            var mappings = identifierMapping.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                           .Select(s => s.Trim())
                                           .ToList();

            foreach (var row in rows)
            {
                if (row.Updates == null || row.Updates.Count == 0)
                    continue;

                List<string> whereParts = new List<string>();
                bool missingId = false;

                foreach (var map in mappings)
                {
                    var parts = map.Split(':');
                    string excelCol = parts[0].Trim();
                    string dbCol = parts.Length > 1 ? parts[1].Trim() : excelCol;

                    if (row.Identifiers.TryGetValue(excelCol, out string val) && !string.IsNullOrEmpty(val))
                    {
                        whereParts.Add($"{dbCol} = '{val.Replace("'", "''")}'");
                    }
                    else
                    {
                        missingId = true;
                        break;
                    }
                }

                if (missingId)
                {
                    Console.WriteLine($"Warning: Row skipped due to missing identifier values.");
                    continue;
                }

                List<string> setParts = new List<string>();
                foreach (var u in row.Updates)
                {
                    string safeValue = (u.Value ?? "").Replace("'", "''");
                    setParts.Add($"[{u.Column}] = '{safeValue}'");
                }

                string sql =
                    $"UPDATE {tableName} SET {string.Join(", ", setParts)} " +
                    $"WHERE {string.Join(" AND ", whereParts)};";

                sb.AppendLine(sql);
                updateCount++;
            }

            if (updateCount > 0)
            {
                string folderPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts");
                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }

                string filename = $"Update_Script_{DateTime.Now:yyyyMMdd_HHmmss}.sql";
                string fullPath = Path.Combine(folderPath, filename);

                File.WriteAllText(fullPath, sb.ToString());

                Console.WriteLine($"SQL File Generated Successfully: {filename}");
                Console.WriteLine($"Full Path: {fullPath}");
                Console.WriteLine($"Total records in script: {updateCount}");
            }
            else
            {
                Console.WriteLine("No valid updates found to generate script.");
            }
        }
    }
}

