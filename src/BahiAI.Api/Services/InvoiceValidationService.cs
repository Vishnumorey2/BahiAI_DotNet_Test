using BahiAI.Api.Models;
using System.Text.RegularExpressions;

namespace BahiAI.Api.Services;

public class InvoiceValidationService
{
    private const decimal Tolerance = 0.02m;

    public InvoiceValidationResponse Validate(IndianInvoice invoice)
    {
        var errors = new List<ValidationIssue>();
        var warnings = new List<ValidationIssue>();

        var items = invoice.Items ?? new List<InvoiceItem>();

        // 1. Required field validation
        if (string.IsNullOrWhiteSpace(invoice.SupplierName))
        {
            errors.Add(new ValidationIssue(
                "MISSING_SUPPLIER",
                "Supplier name is missing."));
        }

        if (string.IsNullOrWhiteSpace(invoice.InvoiceNumber))
        {
            errors.Add(new ValidationIssue(
                "MISSING_INVOICE_NUMBER",
                "Invoice number is missing."));
        }

        if (invoice.InvoiceDate == null)
        {
            errors.Add(new ValidationIssue(
                "MISSING_INVOICE_DATE",
                "Invoice date is missing."));
        }

        if (invoice.TotalAmount <= 0)
        {
            errors.Add(new ValidationIssue(
                "INVALID_TOTAL_AMOUNT",
                "Invoice total amount must be greater than zero."));
        }

        // 2. Header amount validation
        var calculatedTotal =
            invoice.TaxableAmount +
            invoice.CGST +
            invoice.SGST +
            invoice.IGST;

        if (Math.Abs(calculatedTotal - invoice.TotalAmount) > Tolerance)
        {
            errors.Add(new ValidationIssue(
                "INVOICE_TOTAL_MISMATCH",
                $"Invoice total mismatch. Calculated: {calculatedTotal}, " +
                $"Invoice total: {invoice.TotalAmount}"));
        }

        // 3. Line item taxable amount validation
        var itemTaxableTotal = items.Sum(x => x.TaxableAmount);

        if (Math.Abs(itemTaxableTotal - invoice.TaxableAmount) > Tolerance)
        {
            errors.Add(new ValidationIssue(
                "ITEM_TAXABLE_MISMATCH",
                $"Item taxable amount mismatch. Items total: {itemTaxableTotal}, " +
                $"Invoice taxable amount: {invoice.TaxableAmount}"));
        }

        // 4. Line item tax validation
        var itemCGST = items.Sum(x => x.CGST);
        var itemSGST = items.Sum(x => x.SGST);
        var itemIGST = items.Sum(x => x.IGST);

        if (Math.Abs(itemCGST - invoice.CGST) > Tolerance)
        {
            warnings.Add(new ValidationIssue(
                "CGST_MISMATCH",
                "Line-item CGST differs from invoice-level CGST."));
        }

        if (Math.Abs(itemSGST - invoice.SGST) > Tolerance)
        {
            warnings.Add(new ValidationIssue(
                "SGST_MISMATCH",
                "Line-item SGST differs from invoice-level SGST."));
        }

        if (Math.Abs(itemIGST - invoice.IGST) > Tolerance)
        {
            warnings.Add(new ValidationIssue(
                "IGST_MISMATCH",
                "Line-item IGST differs from invoice-level IGST."));
        }

        // 5. GST tax type validation
        if (invoice.IGST > 0 &&
            (invoice.CGST > 0 || invoice.SGST > 0))
        {
            errors.Add(new ValidationIssue(
                "MIXED_TAX_TYPES",
                "Invoice contains both IGST and CGST/SGST. Please verify tax classification."));
        }

        // 6. GSTIN basic validation
        if (!string.IsNullOrWhiteSpace(invoice.SupplierGSTIN) &&
            !IsValidGSTINFormat(invoice.SupplierGSTIN))
        {
            warnings.Add(new ValidationIssue(
                "INVALID_SUPPLIER_GSTIN_FORMAT",
                "Supplier GSTIN format appears invalid."));
        }

        if (!string.IsNullOrWhiteSpace(invoice.BuyerGSTIN) &&
            !IsValidGSTINFormat(invoice.BuyerGSTIN))
        {
            warnings.Add(new ValidationIssue(
                "INVALID_BUYER_GSTIN_FORMAT",
                "Buyer GSTIN format appears invalid."));
        }

        // 7. Invoice item validation
        if (items.Count == 0)
        {
            warnings.Add(new ValidationIssue(
                "NO_LINE_ITEMS",
                "No invoice line items were extracted."));
        }

        // 8. Negative amount validation
        if (invoice.TaxableAmount < 0 ||
            invoice.CGST < 0 ||
            invoice.SGST < 0 ||
            invoice.IGST < 0)
        {
            errors.Add(new ValidationIssue(
                "NEGATIVE_AMOUNT",
                "Invoice contains negative amounts."));
        }

        return new InvoiceValidationResponse(
            IsValid: errors.Count == 0,
            Errors: errors,
            Warnings: warnings
        );
    }

    private static bool IsValidGSTINFormat(string gstin)
    {
        return Regex.IsMatch(
            gstin,
            @"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$");
    }
}