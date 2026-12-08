using Azure;
using Azure.AI.DocumentIntelligence;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nichotan.Application.Applications;
using Nichotan.Domain.Common;

namespace Nichotan.Infrastructure.Services;

public class DocumentReadingOptions
{
    /// <summary>The Azure Document Intelligence endpoint. Empty turns scan reading off.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>"prebuilt-layout" reads printed labels; a custom model trained on the Nichotan form can replace it.</summary>
    public string ModelId { get; set; } = "prebuilt-layout";

    public int TimeoutSeconds { get; set; } = 60;
}

/// <summary>
/// Reads scans with Azure Document Intelligence. The app signs in with its managed identity (locally: your az login), so there is no
/// key to store. Scan contents are never logged.
/// </summary>
public class AzureFormScanReader : IFormScanReader
{
    private readonly DocumentIntelligenceClient _client;
    private readonly DocumentReadingOptions _options;
    private readonly ILogger<AzureFormScanReader> _logger;

    public AzureFormScanReader(IOptions<DocumentReadingOptions> options, ILogger<AzureFormScanReader> logger)
    {
        _options = options.Value;
        _logger = logger;
        // AZURE_CLIENT_ID (set on the container app) selects the user-assigned managed identity.
        _client = new DocumentIntelligenceClient(new Uri(_options.Endpoint), AzureCredentials.Create());
    }

    public bool IsAvailable => true;

    private bool IsPrebuilt => _options.ModelId.StartsWith("prebuilt-", StringComparison.OrdinalIgnoreCase);

    public async Task<ScannedDocument> ReadAsync(Stream content, string contentType, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        try
        {
            var request = new AnalyzeDocumentOptions(_options.ModelId, await BinaryData.FromStreamAsync(content, timeout.Token));
            // Labelled fields come from the key-value feature for the prebuilt model; a custom model returns its own fields.
            if (IsPrebuilt) request.Features.Add(DocumentAnalysisFeature.KeyValuePairs);
            var operation = await _client.AnalyzeDocumentAsync(WaitUntil.Completed, request, timeout.Token);
            return ToScan(operation.Value);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Reading a scan timed out after {Seconds}s.", _options.TimeoutSeconds);
            throw new DomainException("Reading the scan took too long. Try again, or enter the answers by hand.");
        }
        catch (RequestFailedException ex)
        {
            _logger.LogWarning("Reading a scan failed: {Status} {Code}.", ex.Status, ex.ErrorCode);
            throw new DomainException("The scan couldn't be read. Try again, or enter the answers by hand.");
        }
        catch (AuthenticationFailedException ex)
        {
            _logger.LogError(ex, "Couldn't sign in to the document reading service.");
            throw new DomainException("The scan couldn't be read. Try again, or enter the answers by hand.");
        }
    }

    private static ScannedDocument ToScan(AnalyzeResult result)
    {
        var fields = new List<ScannedField>();
        foreach (var pair in result.KeyValuePairs ?? [])
        {
            fields.Add(new ScannedField(pair.Key.Content, pair.Value?.Content, pair.Confidence));
        }

        // A custom model's fields are named after the form's paths. A checkbox is named "path=Option" and gives the option when ticked.
        foreach (var document in result.Documents ?? [])
        {
            foreach (var (name, field) in document.Fields)
            {
                if (field.FieldType == DocumentFieldType.SelectionMark)
                {
                    var at = name.IndexOf('=');
                    if (at > 0 && field.ValueSelectionMark == DocumentSelectionMarkState.Selected)
                    {
                        fields.Add(new ScannedField(name[..at], name[(at + 1)..], field.Confidence));
                    }
                    continue;
                }
                fields.Add(new ScannedField(name, field.Content, field.Confidence));
            }
        }

        var tables = (result.Tables ?? [])
            .Select(t => new ScannedTable(t.Cells.Select(c => new ScannedCell(c.RowIndex, c.ColumnIndex, c.Content ?? string.Empty)).ToList()))
            .ToList();
        var lines = (result.Pages ?? []).SelectMany(p => p.Lines ?? []).Select(l => l.Content).ToList();
        return new ScannedDocument(fields, tables, lines);
    }
}
