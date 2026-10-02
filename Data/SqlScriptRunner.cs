using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using MySqlConnector;

namespace ArcangelPos.Data
{
    /// <summary>
    /// Ejecuta un script SQL completo, soportando la directiva DELIMITER
    /// (necesaria para procedimientos/funciones) y comentarios.
    /// MySqlConnector no incluye MySqlScript en esta versión, por eso se
    /// implementa un divisor de sentencias propio.
    /// </summary>
    public static class SqlScriptRunner
    {
        /// <summary>
        /// Divide un script SQL en sentencias individuales, respetando
        /// DELIMITER, cadenas, backticks y comentarios.
        /// </summary>
        public static List<string> SplitStatements(string sql)
        {
            var statements = new List<string>();
            string currentDelim = ";";
            var build = new StringBuilder();
            bool atStmtStart = true;

            int i = 0;
            int n = sql.Length;
            while (i < n)
            {
                char ch = sql[i];
                char next = (i + 1 < n) ? sql[i + 1] : '\0';

                // Detectar directiva DELIMITER (solo al inicio de una sentencia, fuera de comillas)
                if (atStmtStart && (ch == 'D' || ch == 'd') &&
                    RegionMatchesIgnoreCase(sql, i, "DELIMITER") &&
                    (i + 9 >= n || char.IsWhiteSpace(sql[i + 9])))
                {
                    // Saltar la palabra DELIMITER
                    i += 9;
                    // Leer el nuevo delimitador hasta fin de línea
                    var delim = new StringBuilder();
                    while (i < n && sql[i] != '\n' && sql[i] != '\r')
                    {
                        if (!char.IsWhiteSpace(sql[i])) delim.Append(sql[i]);
                        i++;
                    }
                    if (delim.Length > 0) currentDelim = delim.ToString();
                    // Saltar el salto de línea
                    while (i < n && (sql[i] == '\n' || sql[i] == '\r')) i++;
                    continue;
                }

                // Comentario de línea: --
                if (ch == '-' && next == '-')
                {
                    while (i < n && sql[i] != '\n') i++;
                    continue;
                }
                // Comentario de línea: #
                if (ch == '#')
                {
                    while (i < n && sql[i] != '\n') i++;
                    continue;
                }
                // Comentario de bloque: /* ... */
                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(sql[i] == '*' && sql[i + 1] == '/')) i++;
                    i += 2;
                    continue;
                }

                // Comillas simples
                if (ch == '\'')
                {
                    build.Append(ch); i++; atStmtStart = false;
                    while (i < n)
                    {
                        build.Append(sql[i]);
                        if (sql[i] == '\\' && i + 1 < n) { build.Append(sql[i + 1]); i += 2; continue; }
                        if (sql[i] == '\'') { i++; break; }
                        i++;
                    }
                    continue;
                }
                // Comillas dobles
                if (ch == '"')
                {
                    build.Append(ch); i++; atStmtStart = false;
                    while (i < n)
                    {
                        build.Append(sql[i]);
                        if (sql[i] == '\\' && i + 1 < n) { build.Append(sql[i + 1]); i += 2; continue; }
                        if (sql[i] == '"') { i++; break; }
                        i++;
                    }
                    continue;
                }
                // Backticks (identificadores)
                if (ch == '`')
                {
                    build.Append(ch); i++; atStmtStart = false;
                    while (i < n)
                    {
                        build.Append(sql[i]);
                        if (sql[i] == '`') { i++; break; }
                        i++;
                    }
                    continue;
                }

                // Coincidencia con el delimitador actual
                if (!atStmtStart && RegionMatches(sql, i, currentDelim))
                {
                    string stmt = build.ToString().Trim();
                    if (stmt.Length > 0) statements.Add(stmt);
                    build.Clear();
                    i += currentDelim.Length;
                    atStmtStart = true;
                    continue;
                }

                build.Append(ch);
                if (!char.IsWhiteSpace(ch)) atStmtStart = false;
                i++;
            }

            string last = build.ToString().Trim();
            if (last.Length > 0) statements.Add(last);

            return statements;
        }

        /// <summary>
        /// Ejecuta un script SQL completo sobre la conexión dada.
        /// </summary>
        public static async Task ExecuteAsync(MySqlConnection connection, string sql)
        {
            var statements = SplitStatements(sql);
            foreach (var stmt in statements)
            {
                using var cmd = new MySqlCommand(stmt, connection);
                cmd.CommandTimeout = 120;
                await cmd.ExecuteNonQueryAsync();
            }
        }

        private static bool RegionMatches(string s, int start, string target)
        {
            if (start + target.Length > s.Length) return false;
            for (int k = 0; k < target.Length; k++)
                if (s[start + k] != target[k]) return false;
            return true;
        }

        private static bool RegionMatchesIgnoreCase(string s, int start, string target)
        {
            if (start + target.Length > s.Length) return false;
            for (int k = 0; k < target.Length; k++)
                if (char.ToUpperInvariant(s[start + k]) != char.ToUpperInvariant(target[k])) return false;
            return true;
        }
    }
}