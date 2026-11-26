using BahiAI.Api.Models;
using System.Collections.Concurrent;

namespace BahiAI.Api.Services;

public class DocumentStore
{
    private readonly ConcurrentDictionary<string, DocumentRecord> _items = new();

    public IEnumerable<DocumentRecord> All() =>
        _items.Values.OrderByDescending(x => x.UploadedAt);

    public DocumentRecord Add(
        string fileName,
        string? extractedJson = null,
        IndianInvoice? parsedInvoice = null,
        InvoiceValidationResponse? validation = null)
    {
        var id = Guid.NewGuid().ToString("N");

        var item = new DocumentRecord(
            Id: id,
            FileName: fileName,
            Status: "Uploaded",
            UploadedAt: DateTime.UtcNow,
            ExtractedJson: extractedJson,
            ApprovalNote: null,
            ParsedInvoice: parsedInvoice,
            Validation: validation
        );

        _items[id] = item;

        return item;
    }

    public DocumentRecord? Get(string id) =>
        _items.TryGetValue(id, out var document) ? document : null;

    // Update corrected invoice data after document review.
    public DocumentRecord? Review(
        string id,
        IndianInvoice correctedInvoice,
        InvoiceValidationResponse validation)
    {
        if (!_items.TryGetValue(id, out var document))
            return null;

        // Only Uploaded documents can be reviewed.
        if (document.Status != "Uploaded")
            return null;

        var updated = document with
        {
            ParsedInvoice = correctedInvoice,
            Validation = validation
        };

        // Atomic update prevents conflicting simultaneous edits.
        return _items.TryUpdate(id, updated, document)
            ? updated
            : null;
    }

    public DocumentRecord? Approve(string id, string note)
    {
        if (!_items.TryGetValue(id, out var document))
            return null;

        // Only Uploaded documents can be approved.
        if (document.Status != "Uploaded")
            return null;

        // Prevent approval if validation has blocking errors.
        if (document.Validation != null && !document.Validation.IsValid)
            return null;

        var updated = document with
        {
            Status = "Approved",
            ApprovalNote = note
        };

        // Atomic update prevents conflicting simultaneous decisions.
        return _items.TryUpdate(id, updated, document)
            ? updated
            : null;
    }

    public DocumentRecord? Reject(string id, string note)
    {
        if (!_items.TryGetValue(id, out var document))
            return null;

        // Only Uploaded documents can be rejected.
        if (document.Status != "Uploaded")
            return null;

        var updated = document with
        {
            Status = "Rejected",
            ApprovalNote = note
        };

        // Atomic update prevents conflicting simultaneous decisions.
        return _items.TryUpdate(id, updated, document)
            ? updated
            : null;
    }
}