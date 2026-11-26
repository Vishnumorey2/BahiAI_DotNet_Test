using System.Diagnostics;

namespace BahiAI.Api.Services;

public class PaddleOcrService
{
    public async Task<string> ProcessAsync(string inputFile, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        var startInfo = new ProcessStartInfo
        {
            FileName = "paddleocr-sharp",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add("parse");
        startInfo.ArgumentList.Add(inputFile);
        startInfo.ArgumentList.Add("--output-dir");
        startInfo.ArgumentList.Add(outputDirectory);

        using var process = new Process
        {
            StartInfo = startInfo
        };

        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (process.ExitCode != 0)
        {
            throw new Exception($"PaddleOCR failed: {stderr}\n{stdout}");
        }

        var jsonFile = Directory.GetFiles(
            outputDirectory,
            "*.json"
        ).FirstOrDefault();

        if (jsonFile == null)
        {
            throw new Exception("PaddleOCR completed but JSON output was not found.");
        }

        return await File.ReadAllTextAsync(jsonFile);
    }
}