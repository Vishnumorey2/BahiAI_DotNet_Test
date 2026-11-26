namespace BahiAI.Api.Models;
public record TallyHealth(bool Connected, string Message, string Url);
public record TallyCompany(string Name);
public record TallyMaster(string Name, string Parent, string Type, string? ClosingBalance = null);
public record DocumentRecord(
    string Id,
    string FileName,
    string Status,
    DateTime UploadedAt,
    string? ExtractedJson = null,
    string? ApprovalNote = null,
    IndianInvoice? ParsedInvoice = null,
    InvoiceValidationResponse? Validation = null
);
public record PostVoucherRequest(string Company, string VoucherXml);
public record ApprovalRequest(string Note);

public record DocumentReviewRequest(IndianInvoice Invoice);

public record IndianInvoice(
    string? SupplierName,
    string? SupplierGSTIN,
    string? SupplierPAN,
    string? InvoiceNumber,
    DateTime? InvoiceDate,
    string? BuyerName,
    string? BuyerGSTIN,
    string? PlaceOfSupply,
    decimal TaxableAmount,
    decimal CGST,
    decimal SGST,
    decimal IGST,
    decimal TotalAmount,
    List<InvoiceItem> Items
);

public record InvoiceItem(
    string? ItemName,
    string? HSN,
    decimal Quantity,
    string? Unit,
    decimal Rate,
    decimal TaxableAmount,
    decimal CGST,
    decimal SGST,
    decimal IGST,
    decimal TotalAmount
);

public record ValidationIssue(
    string Code,
    string Message
);

public record InvoiceValidationResponse(
    bool IsValid,
    List<ValidationIssue> Errors,
    List<ValidationIssue> Warnings
);
