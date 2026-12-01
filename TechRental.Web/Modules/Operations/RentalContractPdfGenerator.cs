using System.Diagnostics;

namespace TechRental.Web.Modules.Operations;

/// <summary>Prints the same A4 Razor contract page customers and staff see to a PDF.</summary>
public static class RentalContractPdfGenerator
{
    public static async Task<byte[]> GenerateAsync(string contractHtml, CancellationToken cancellationToken = default)
    {
        var edgePath = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft", "Edge", "Application", "msedge.exe")
        }.FirstOrDefault(File.Exists);
        if (string.IsNullOrWhiteSpace(edgePath))
            throw new InvalidOperationException("Không tìm thấy Microsoft Edge để xuất hợp đồng A4 thành PDF.");

        var tempRoot = Path.Combine(Path.GetTempPath(), "TechRentalContracts");
        Directory.CreateDirectory(tempRoot);
        var workDirectory = Path.GetFullPath(Path.Combine(tempRoot, Guid.NewGuid().ToString("N")));
        if (!workDirectory.StartsWith(Path.GetFullPath(tempRoot) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Đường dẫn xuất hợp đồng không hợp lệ.");
        Directory.CreateDirectory(workDirectory);

        var htmlPath = Path.Combine(workDirectory, "contract.html");
        var pdfPath = Path.Combine(workDirectory, "contract.pdf");
        try
        {
            await File.WriteAllTextAsync(htmlPath, contractHtml, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken);
            var startInfo = new ProcessStartInfo(edgePath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            startInfo.ArgumentList.Add("--headless");
            startInfo.ArgumentList.Add("--disable-gpu");
            startInfo.ArgumentList.Add("--no-first-run");
            startInfo.ArgumentList.Add("--no-pdf-header-footer");
            startInfo.ArgumentList.Add($"--user-data-dir={Path.Combine(workDirectory, "profile")}");
            startInfo.ArgumentList.Add($"--print-to-pdf={pdfPath}");
            startInfo.ArgumentList.Add(new Uri(htmlPath).AbsoluteUri);

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Không khởi chạy được Microsoft Edge để xuất hợp đồng.");
            var stdOutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stdErrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                throw new InvalidOperationException("Xuất hợp đồng PDF quá thời gian cho phép.");
            }

            await Task.WhenAll(stdOutTask, stdErrTask);
            if (process.ExitCode != 0 || !File.Exists(pdfPath) || new FileInfo(pdfPath).Length == 0)
            {
                throw new InvalidOperationException($"Microsoft Edge không xuất được hợp đồng PDF. {stdErrTask.Result}");
            }

            return await File.ReadAllBytesAsync(pdfPath, cancellationToken);
        }
        finally
        {
            try
            {
                if (Directory.Exists(workDirectory)) Directory.Delete(workDirectory, recursive: true);
            }
            catch (Exception)
            {
            }
        }
    }
}
