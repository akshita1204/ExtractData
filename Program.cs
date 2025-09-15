using Newtonsoft.Json.Linq;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        string apiKey = "";

        Console.Write("Enter file path (PDF/Image): ");
        string filePath = args.Length > 0 ? args[0] : Console.ReadLine();

        if (!File.Exists(filePath))
        {
            Console.WriteLine("File not found: " + filePath);
            return;
        }

        string ext = Path.GetExtension(filePath).ToLower();


        if (ext == ".webp")
        {
            string newPath = Path.ChangeExtension(filePath, ".png");
            using (var img = Image.Load(filePath))
            {
                img.Save(newPath, new PngEncoder());
            }
            filePath = newPath;
            ext = ".png";
            Console.WriteLine($"ℹ️ Converted .webp to .png: {newPath}");
        }

     
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("x-api-key", apiKey);

        using var content = new MultipartFormDataContent();
        var fileBytes = File.ReadAllBytes(filePath);
        var fileContent = new ByteArrayContent(fileBytes);

        string mimeType = ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => "application/pdf"
        };
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(mimeType);

        content.Add(fileContent, "input", Path.GetFileName(filePath));

        Console.WriteLine("📤 Uploading file...");

        HttpResponseMessage response = await client.PostAsync("https://trigger.extracttable.com/", content);
        string result = await response.Content.ReadAsStringAsync();

        Console.WriteLine("\nRaw API Response:\n" + result);

        if (response.IsSuccessStatusCode)
        {
            try
            {
                JObject json = JObject.Parse(result);
                JArray tables = (JArray)json["Tables"];
                if (tables == null || tables.Count == 0)
                {
                    Console.WriteLine("⚠️ No tables found in the document.");
                    return;
                }

                using var writer = new StreamWriter("output.csv");

                foreach (var table in tables)
                {
                    var tableJson = table["TableJson"];
                    if (tableJson == null) continue;

                    Console.WriteLine("\n--- Table ---");

                   
                    int colCount = tableJson.First.First.Count();
                    int[] colWidths = new int[colCount];

                    
                    foreach (var row in tableJson)
                    {
                        var cells = row.First;
                        int i = 0;
                        foreach (var cell in cells)
                        {
                            colWidths[i] = Math.Max(colWidths[i], cell.First.ToString().Length);
                            i++;
                        }
                    }

                    
                    foreach (var row in tableJson)
                    {
                        var cells = row.First;
                        int i = 0;
                        string[] csvRow = new string[colCount];

                        foreach (var cell in cells)
                        {
                            string text = cell.First.ToString();
                            Console.Write(text.PadRight(colWidths[i] + 3));
                            csvRow[i] = text.Replace(",", ";"); 
                            i++;
                        }
                        Console.WriteLine();
                        writer.WriteLine(string.Join(",", csvRow));
                    }
                }

                Console.WriteLine("Table saved to output.csv");
            }
            catch (Exception ex)
            {
                Console.WriteLine("JSON Parse Error: " + ex.Message);
            }
        }
        else
        {
            Console.WriteLine("API Error: " + response.StatusCode);
        }
    }
}
