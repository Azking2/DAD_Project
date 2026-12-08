using System.Diagnostics;
using System.Text;

namespace ListLink.Desktop.Services;

public static class ReceiptPrinter
{
    public static async Task PrintAsync(string receipt)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows printing is required.");
        // Use the Windows desktop print dialog. Receipt text travels through stdin as data.
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,
            @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
            StandardInputEncoding = new UTF8Encoding(false)
        };
        info.ArgumentList.Add("-NoProfile");
        info.ArgumentList.Add("-STA");
        info.ArgumentList.Add("-Command");
        info.ArgumentList.Add("""
            $ErrorActionPreference = 'Stop'
            [Console]::InputEncoding = [Text.Encoding]::UTF8
            $receipt = [Console]::In.ReadToEnd()
            Add-Type -AssemblyName PresentationFramework
            $dialog = New-Object System.Windows.Controls.PrintDialog
            if ($dialog.ShowDialog()) {
                $doc = New-Object System.Windows.Documents.FlowDocument
                $paragraph = New-Object System.Windows.Documents.Paragraph
                $paragraph.Inlines.Add($receipt)
                $doc.Blocks.Add($paragraph)
                $doc.ColumnWidth = $dialog.PrintableAreaWidth
                $dialog.PrintDocument(([System.Windows.Documents.IDocumentPaginatorSource]$doc).DocumentPaginator, 'ListLink payment receipt')
            }
            """);
        using var process = Process.Start(info) ?? throw new IOException("Could not open the print dialog.");
        await process.StandardInput.WriteAsync(receipt);
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new IOException("Windows could not print the receipt. Check the printer and try again.");
    }
}
