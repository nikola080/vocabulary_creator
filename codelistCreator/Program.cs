using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using NPOI.SS.Formula.PTG;
using System.Text;

namespace codelistCreator;

class CodelistCreator
{
    private string csvPath;
    private string queryPath; // interpreted as folder path where SQL file should be placed
    private string tableName;
    private string columnNames;
    private string createQuery;
    private string insertQuery;
    public CodelistCreator(string queryPath, string tableName, string csvPath)
    {
        this.csvPath = csvPath;
        this.tableName = tableName;
        this.queryPath = queryPath;
        this.createQuery = $"CREATE TABLE IF NOT EXISTS vocabulary.\"{tableName}\" (\n _id serial4 UNIQUE,\n";
        this.insertQuery = $"INSERT INTO vocabulary.\"{tableName}\" \n";
    }
    public void CreateCodelists()
    {
        
        if (!File.Exists(csvPath))
        {
            System.Console.WriteLine($"CSV file not found: {csvPath}");
            return;
        }

        var content = File.ReadAllText(csvPath);
        // remove newline characters that occur inside quoted fields so reading line-by-line is safe
        content = PreprocessCsvContent(content);

        var lines = content.Split('\n');
        if (lines.Length == 0 || lines.All(string.IsNullOrWhiteSpace))
        {
            System.Console.WriteLine("CSV file is empty.");
            return;
        }

        // parse CSV lines into fields
        var rows = new List<string[]>();
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            rows.Add(ParseCsvLine(line));
        }

        if (rows.Count == 0)
        {
            System.Console.WriteLine("No CSV rows found after preprocessing.");
            return;
        }

        List<string> columnNamesList = new List<string>();
        for (var i = 0; i < rows[0].Length; i++)
        {
            if (i == 0)
            {
                rows[0][i] = this.createQuery += "\"Code" + "\" TEXT PRIMARY KEY,\n";
                columnNamesList.Add("\"Code\"");
                continue;
            }
            this.createQuery += "\"" + rows[0][i] + "\" TEXT " + ((i < rows[0].Length - 1) ? ",\n" : "\n");
            columnNamesList.Add("\"" + rows[0][i] + "\"");
        }
        createQuery += ");";
        this.columnNames = string.Join(", ", columnNamesList);

        
        this.insertQuery += "(" + this.columnNames + ")\n VALUES \n(";
        foreach (var row in rows)
        {
            if(row == rows[0]) continue;
            for (int i = 0; i < row.Length; i++)
            {
                row[i] = row[i].Trim();
                this.insertQuery += "'" + row[i] + "'" + ((i == row.Length - 1) ? "" : ",");
            }
            if(row.Length < rows[0].Length)
            {
                this.insertQuery += ",";
                for (var i = row.Length; i < rows[0].Length; i++)
                {
                    this.insertQuery += "''" + ((i == rows[0].Length - 1) ? "" : ",");
                }
            }
            this.insertQuery += (row != rows.Last()) ? "),\n(" : ");";
        }

        // queryPath is expected to be a folder path. Do not create folder or file if folder doesn't exist.
        if (!Directory.Exists(this.queryPath))
        {
            System.Console.WriteLine($"Target folder for SQL file does not exist: {this.queryPath}");
            System.Console.WriteLine("SQL file will not be written. Provide an existing folder.");
            return;
        }

        string fileName = this.tableName + ".sql";
        string fullPath = Path.Combine(this.queryPath, fileName);
        File.WriteAllText(fullPath, this.createQuery + "\n\n" + this.insertQuery);

    }

    // Remove newlines that appear inside quoted CSV fields so lines represent records correctly
    private string PreprocessCsvContent(string content)
    {
        if (string.IsNullOrEmpty(content)) return content;
        var sb = new StringBuilder(content.Length);
        bool inQuotes = false;

        for (int i = 0; i < content.Length; i++)
        {
            char ch = content[i];

            if (ch == '"')
            {
                // handle escaped quote "" inside quoted field: append both and advance
                if (i + 1 < content.Length && content[i + 1] == '"')
                {
                    sb.Append('"');
                    sb.Append('"');
                    i++; // skip second quote
                    continue;
                }

                inQuotes = !inQuotes;
                sb.Append('"');
                continue;
            }

            if ((ch == '\r' || ch == '\n') && inQuotes)
            {
                // replace newline inside quotes with a single space to avoid concatenating words
                sb.Append(' ');
                // if CRLF, skip the LF after CR
                if (ch == '\r' && i + 1 < content.Length && content[i + 1] == '\n') i++;
                continue;
            }

            if (ch == '\r')
            {
                // normalize CR to LF
                if (i + 1 < content.Length && content[i + 1] == '\n')
                {
                    sb.Append('\n');
                    i++; // skip LF
                }
                else
                {
                    sb.Append('\n');
                }
                continue;
            }

            if (ch == '\n')
            {
                sb.Append('\n');
                continue;
            }

            sb.Append(ch);
        }

        return sb.ToString();
    }

    // Minimal CSV line parser that supports quoted fields containing commas and double quotes
    private string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        if (string.IsNullOrEmpty(line))
        {
            return fields.ToArray();
        }

        int i = 0;
        int len = line.Length;
        while (i < len)
        {
            if (line[i] == '"')
            {
                // quoted field
                i++; // skip opening quote
                var start = i;
                var sb = new System.Text.StringBuilder();
                bool inQuotes = true;
                while (i < len && inQuotes)
                {
                    if (line[i] == '"')
                    {
                        // may be escaped quote
                        if (i + 1 < len && line[i + 1] == '"')
                        {
                            sb.Append('"');
                            i += 2;
                        }
                        else
                        {
                            inQuotes = false;
                            i++; // skip closing quote
                        }
                    }
                    else
                    {
                        sb.Append(line[i]);
                        i++;
                    }
                }

                // skip optional comma
                if (i < len && line[i] == ',') i++;
                fields.Add(sb.ToString());
            }
            else
            {
                // unquoted field
                var start = i;
                while (i < len && line[i] != ',') i++;
                fields.Add(line.Substring(start, i - start));
                if (i < len && line[i] == ',') i++;
            }
        }

        return fields.ToArray();
    }
}

class Program
{
    static void Main(string[] args)
    {
        // queryPath: existing folder where SQL file should be created (do not create folder automatically)
        var creator = new CodelistCreator(@"C:\Users\Korisnik\Desktop\nikola\vocabulary_csvs", "spatialUnitIdentifierScheme", @"C:\Users\Korisnik\Desktop\nikola\vocabulary_csvs\spatialUnitIdentifierScheme.csv");
        creator.CreateCodelists();
    }
}