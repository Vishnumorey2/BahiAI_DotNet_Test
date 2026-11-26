using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Options;
using BahiAI.Api.Options;
using BahiAI.Api.Models;

namespace BahiAI.Api.Services;

public class TallyService(HttpClient http, IOptions<TallyOptions> options)
{
    private readonly string _baseUrl = options.Value.BaseUrl.TrimEnd('/');

    private static string Esc(string value) =>
        System.Security.SecurityElement.Escape(value) ?? "";

    private async Task<string> SendXmlAsync(
        string xml,
        CancellationToken ct = default)
    {
        using var content = new StringContent(
            xml,
            Encoding.UTF8,
            "application/xml");

        using var response = await http.PostAsync(_baseUrl, content, ct);

        var body = await response.Content.ReadAsStringAsync(ct);

        response.EnsureSuccessStatusCode();

        return body;
    }

    // ---------------- HEALTH CHECK ----------------

    public async Task<TallyHealth> HealthAsync(
        CancellationToken ct = default)
    {
        try
        {
            await SendXmlAsync(
                "<ENVELOPE><HEADER><TALLYREQUEST>Export</TALLYREQUEST></HEADER><BODY><EXPORTDATA><REQUESTDESC><REPORTNAME>Company</REPORTNAME></REQUESTDESC></EXPORTDATA></BODY></ENVELOPE>",
                ct);

            return new TallyHealth(
                true,
                "Tally responded to XML request",
                _baseUrl);
        }
        catch (Exception ex)
        {
            return new TallyHealth(
                false,
                ex.Message,
                _baseUrl);
        }
    }

    // ---------------- COMPANY DISCOVERY ----------------

    public async Task<List<TallyCompany>> CompaniesAsync(
        CancellationToken ct = default)
    {
        var xml = """
        <ENVELOPE>
            <HEADER>
                <VERSION>1</VERSION>
                <TALLYREQUEST>EXPORT</TALLYREQUEST>
                <TYPE>COLLECTION</TYPE>
                <ID>List of Companies</ID>
            </HEADER>
            <BODY>
                <DESC>
                    <STATICVARIABLES>
                        <SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT>
                    </STATICVARIABLES>
                </DESC>
            </BODY>
        </ENVELOPE>
        """;

        var body = await SendXmlAsync(xml, ct);

        Console.WriteLine("===== TALLY COMPANIES RAW XML =====");
        Console.WriteLine(body);
        Console.WriteLine("===== END RAW XML =====");

        var doc = XDocument.Parse(body);

        var companies = doc.Descendants()
            .Where(x =>
                x.Name.LocalName.Equals(
                    "COMPANY",
                    StringComparison.OrdinalIgnoreCase) ||
                x.Name.LocalName.Equals(
                    "COMPANYNAME",
                    StringComparison.OrdinalIgnoreCase))
            .Select(x =>
                (string?)x.Attribute("NAME") ?? x.Value)
            .Select(name => name.Trim())
            .Where(name =>
                !string.IsNullOrWhiteSpace(name) &&
                !name.All(char.IsDigit))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => new TallyCompany(name))
            .ToList();

        return companies;
    }

    // ---------------- FETCH TALLY MASTERS ----------------

    public async Task<List<TallyMaster>> MastersAsync(
        string company,
        string collection,
        CancellationToken ct = default)
    {
        var safeCompany = Esc(company);
        var safeCollection = Esc(collection);

        var xml = $"""
        <ENVELOPE>
            <HEADER>
                <VERSION>1</VERSION>
                <TALLYREQUEST>EXPORT</TALLYREQUEST>
                <TYPE>COLLECTION</TYPE>
                <ID>BahiAI {safeCollection} Details</ID>
            </HEADER>
            <BODY>
                <DESC>
                    <STATICVARIABLES>
                        <SVCURRENTCOMPANY>{safeCompany}</SVCURRENTCOMPANY>
                        <SVEXPORTFORMAT>$$SysName:XML</SVEXPORTFORMAT>
                    </STATICVARIABLES>
                    <TDL>
                        <TDLMESSAGE>
                            <COLLECTION
                                NAME="BahiAI {safeCollection} Details"
                                ISMODIFY="No">
                                <TYPE>{safeCollection}</TYPE>
                                <FETCH>Name, Parent</FETCH>
                            </COLLECTION>
                        </TDLMESSAGE>
                    </TDL>
                </DESC>
            </BODY>
        </ENVELOPE>
        """;

        var body = await SendXmlAsync(xml, ct);

        Console.WriteLine("===== TALLY MASTERS RAW XML =====");
        Console.WriteLine(body);
        Console.WriteLine("===== END TALLY MASTERS RAW XML =====");

        // Remove characters invalid in XML 1.0
        body = new string(body
            .Where(c =>
                c == '\t' ||
                c == '\n' ||
                c == '\r' ||
                c >= 0x20)
            .ToArray());

        Console.WriteLine(
            $"Contains 0x04 after cleanup: {body.Contains('\u0004')}");

        // Diagnostic check for invalid XML control characters
        foreach (var c in body)
        {
            if (c < 0x20 &&
                c != '\t' &&
                c != '\n' &&
                c != '\r')
            {
                Console.WriteLine(
                    $"Invalid XML character found: 0x{(int)c:X2}");
            }
        }

        // Remove Tally's invalid XML numeric entity for control character 0x04
body = Regex.Replace(
    body,
    @"&#(?:0*4|x0*4);",
    "",
    RegexOptions.IgnoreCase);

var doc = XDocument.Parse(body);

        var masters = doc.Descendants()
            .Where(x =>
                x.Name.LocalName.Equals(
                    collection,
                    StringComparison.OrdinalIgnoreCase))
            .Select(x => new TallyMaster(
                (string?)x.Attribute("NAME")
                    ?? x.Element("NAME")?.Value
                    ?? "",
                x.Element("PARENT")?.Value ?? "",
                x.Name.LocalName,
                null))
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .DistinctBy(x => new
            {
                x.Name,
                x.Parent
            })
            .ToList();

        Console.WriteLine($"Masters fetched: {masters.Count}");

        return masters;
    }

    // ---------------- POST VOUCHER ----------------

    public async Task<string> PostVoucherAsync(
        string company,
        string voucherXml,
        CancellationToken ct = default)
    {
        var xml = $"""
        <ENVELOPE>
            <HEADER>
                <TALLYREQUEST>Import Data</TALLYREQUEST>
            </HEADER>
            <BODY>
                <IMPORTDATA>
                    <REQUESTDESC>
                        <REPORTNAME>Vouchers</REPORTNAME>
                        <STATICVARIABLES>
                            <SVCURRENTCOMPANY>{Esc(company)}</SVCURRENTCOMPANY>
                        </STATICVARIABLES>
                    </REQUESTDESC>
                    <REQUESTDATA>
                        {voucherXml}
                    </REQUESTDATA>
                </IMPORTDATA>
            </BODY>
        </ENVELOPE>
        """;

        return await SendXmlAsync(xml, ct);
    }
}