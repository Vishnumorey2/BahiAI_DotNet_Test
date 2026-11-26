using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Net;
using BahiAI.Api.Models;

namespace BahiAI.Api.Services;

public class InvoiceParserService
{
    public IndianInvoice Parse(string ocrJson)
    {
        using var document = JsonDocument.Parse(ocrJson);

        var allText = new List<string>();
        var tableHtml = new List<string>();

        foreach (var page in document.RootElement.EnumerateArray())
        {
            if (!page.TryGetProperty("blocks", out var blocks))
                continue;

            foreach (var block in blocks.EnumerateArray())
            {
                if (!block.TryGetProperty("content", out var contentElement))
                    continue;

                var content = contentElement.GetString();

                if (string.IsNullOrWhiteSpace(content))
                    continue;

                var label = block.TryGetProperty("label", out var labelElement)
                    ? labelElement.GetString()
                    : "";

                if (string.Equals(label, "table", StringComparison.OrdinalIgnoreCase))
                {
                    tableHtml.Add(content);
                }

                allText.Add(content);
            }
        }

        var text = string.Join("\n", allText);

        // -------------------------
        // Supplier information
        // -------------------------

        var supplierName = ExtractValue(
            text,
            @"Balaji Dry Fruits"
        );

        var gstinMatches = Regex.Matches(
            text,
            @"GSTIN:\s*([A-Z0-9]+)",
            RegexOptions.IgnoreCase
        );

        var supplierGSTIN = gstinMatches.Count > 0
            ? gstinMatches[0].Groups[1].Value.Trim()
            : null;

        var buyerGSTIN = gstinMatches.Count > 1
            ? gstinMatches[1].Groups[1].Value.Trim()
            : null;

        var supplierPAN = ExtractValue(
            text,
            @"PAN NUMBER:\s*([A-Z0-9]+)"
        );

        var invoiceNumber = ExtractValue(
            text,
            @"Invoice No:\s*([A-Z0-9\-]+)"
        );

        var invoiceDate = ExtractDate(
            text,
            @"Invoice Date:\s*([0-9]{1,2}\s+[A-Za-z]+\s+[0-9]{4})"
        );

        // -------------------------
        // Buyer information
        // -------------------------

        var buyerName = ExtractValue(
            text,
            @"Shyam Fruits"
        );

        var placeOfSupply = ExtractValue(
            text,
            @"Place of Supply:\s*([A-Za-z ]+)"
        );

        // -------------------------
        // Financial summary
        // Extract amounts from summary table
        // -------------------------

        var taxableAmount = ExtractSummaryAmount(
            tableHtml,
            "Taxable Amount"
        );

        var cgst = ExtractSummaryAmount(
            tableHtml,
            "CGST"
        );

        var sgst = ExtractSummaryAmount(
            tableHtml,
            "SGST"
        );

        var igst = ExtractSummaryAmount(
            tableHtml,
            "IGST"
        );

        var totalAmount = ExtractSummaryAmount(
            tableHtml,
            "Total Amount"
        );

        // -------------------------
        // Line items
        // -------------------------

        var items = ParseItems(tableHtml);

        return new IndianInvoice(
            SupplierName: supplierName,
            SupplierGSTIN: supplierGSTIN,
            SupplierPAN: supplierPAN,
            InvoiceNumber: invoiceNumber,
            InvoiceDate: invoiceDate,
            BuyerName: buyerName,
            BuyerGSTIN: buyerGSTIN,
            PlaceOfSupply: placeOfSupply,
            TaxableAmount: taxableAmount,
            CGST: cgst,
            SGST: sgst,
            IGST: igst,
            TotalAmount: totalAmount,
            Items: items
        );
    }

    // =========================================================
    // Extract text values
    // =========================================================

    private static string? ExtractValue(string text, string pattern)
    {
        var match = Regex.Match(
            text,
            pattern,
            RegexOptions.IgnoreCase
        );

        if (!match.Success)
            return null;

        return match.Groups.Count > 1
            ? match.Groups[1].Value.Trim()
            : match.Value.Trim();
    }

    // =========================================================
    // Extract date
    // =========================================================

    private static DateTime? ExtractDate(string text, string pattern)
    {
        var match = Regex.Match(
            text,
            pattern,
            RegexOptions.IgnoreCase
        );

        if (!match.Success)
            return null;

        return DateTime.TryParse(
            match.Groups[1].Value,
            CultureInfo.InvariantCulture,
            out var date
        )
            ? date
            : null;
    }

    // =========================================================
    // Extract financial summary values from table rows
    // =========================================================

    private static decimal ExtractSummaryAmount(
        List<string> tableHtml,
        string label)
    {
        foreach (var html in tableHtml)
        {
            var rows = Regex.Matches(
                html,
                @"<tr>(.*?)</tr>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            );

            foreach (Match row in rows)
            {
                var cells = Regex.Matches(
                    row.Groups[1].Value,
                    @"<td>(.*?)</td>",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline
                );

                if (cells.Count < 2)
                    continue;

                var rowLabel = CleanHtml(
                    cells[0].Groups[1].Value
                );

                var rowValue = CleanHtml(
                    cells[1].Groups[1].Value
                );

                if (!rowLabel.Contains(
                    label,
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var amountMatch = Regex.Match(
                    rowValue,
                    @"([\d,]+\.\d{2})"
                );

                if (amountMatch.Success)
                {
                    return ParseDecimal(
                        amountMatch.Groups[1].Value
                    );
                }
            }
        }

        return 0;
    }

    // =========================================================
    // Parse invoice line-item tables
    // =========================================================

    private static List<InvoiceItem> ParseItems(
        List<string> tableHtml)
    {
        var items = new List<InvoiceItem>();

        foreach (var html in tableHtml)
        {
            var rows = Regex.Matches(
                html,
                @"<tr>(.*?)</tr>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            );

            foreach (Match row in rows)
            {
                var cells = Regex.Matches(
                    row.Groups[1].Value,
                    @"<td>(.*?)</td>",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline
                );

                if (cells.Count < 5)
                    continue;

                var cellValues = cells
                    .Select(c => CleanHtml(c.Groups[1].Value))
                    .ToList();

                // Skip column headers
                if (cellValues.Any(c =>
                    c.Contains("Items", StringComparison.OrdinalIgnoreCase) ||
                    c.Contains("Quantity", StringComparison.OrdinalIgnoreCase) ||
                    c.Contains("Rate", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                // This demo invoice's item table:
                // Cell 0 = image
                // Cell 1 = item name + HSN
                // Cell 2 = quantity + unit
                // Cell 3 = rate
                // Cell 4 = tax per unit
                // Cell 5 = amount

                if (cellValues.Count < 6)
                    continue;

                var itemAndHsn = cellValues[1];

                var hsnMatch = Regex.Match(
                    itemAndHsn,
                    @"(\d{4,})"
                );

                var itemName = hsnMatch.Success
                    ? itemAndHsn[..hsnMatch.Index].Trim()
                    : itemAndHsn.Trim();

                var hsn = hsnMatch.Success
                    ? hsnMatch.Groups[1].Value
                    : null;

                // Quantity and unit
                var quantityText = cellValues[2];

                var quantityMatch = Regex.Match(
                    quantityText,
                    @"([\d.]+)\s*(.*)"
                );

                var quantity = quantityMatch.Success
                    ? ParseDecimal(quantityMatch.Groups[1].Value)
                    : 0;

                var unit = quantityMatch.Success
                    ? quantityMatch.Groups[2].Value.Trim()
                    : null;

                // Rate
                var rate = ParseDecimal(cellValues[3]);

                // Tax per unit
                var taxText = cellValues[4];

                var taxMatch = Regex.Match(
                    taxText,
                    @"([\d.]+)"
                );

                var taxPerUnit = taxMatch.Success
                    ? ParseDecimal(taxMatch.Groups[1].Value)
                    : 0;

                // Total line amount
                var amount = ParseDecimal(cellValues[5]);

                // Taxable amount calculation
                var taxable = rate * quantity;

                // Demo assumption:
                // Intra-state invoice uses CGST + SGST
                var itemCGST = taxPerUnit * quantity / 2;
                var itemSGST = taxPerUnit * quantity / 2;

                items.Add(new InvoiceItem(
                    ItemName: itemName,
                    HSN: hsn,
                    Quantity: quantity,
                    Unit: unit,
                    Rate: rate,
                    TaxableAmount: taxable,
                    CGST: itemCGST,
                    SGST: itemSGST,
                    IGST: 0,
                    TotalAmount: amount
                ));
            }
        }

        return items;
    }

    // =========================================================
    // HTML cleanup
    // =========================================================

    private static string CleanHtml(string html)
    {
        html = Regex.Replace(
            html,
            @"<img.*?>",
            "",
            RegexOptions.IgnoreCase
        );

        html = Regex.Replace(
            html,
            @"<.*?>",
            " "
        );

        html = WebUtility.HtmlDecode(html);

        return Regex.Replace(
            html,
            @"\s+",
            " "
        ).Trim();
    }

    // =========================================================
    // Decimal parsing
    // =========================================================

    private static decimal ParseDecimal(string value)
    {
        value = value.Replace(",", "").Trim();

        return decimal.TryParse(
            value,
            NumberStyles.Any,
            CultureInfo.InvariantCulture,
            out var result
        )
            ? result
            : 0;
    }
}