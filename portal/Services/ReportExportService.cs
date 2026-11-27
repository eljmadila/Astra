using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.ViewModels.Reports;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Services;

public interface IReportExportService
{
    /// <summary>
    /// Protects against Spreadsheet Formula Injection (CSV/XLSX injection) by prefixing cells
    /// that begin with '=', '+', '-', '@', Tab, or CR with a leading single quote "'".
    /// </summary>
    string SanitizeCellForSpreadsheet(string? value);

    string SanitizeFileName(string rawName, string extension);

    Task WriteExcelToStreamAsync(
        Stream outputStream,
        ReportMetadataHeader metadata,
        IReadOnlyList<string> columnHeaders,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default);

    Task<byte[]> GenerateExcelBytesAsync(
        ReportMetadataHeader metadata,
        IReadOnlyList<string> columnHeaders,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default);

    Task WritePdfToStreamAsync(
        Stream outputStream,
        ReportMetadataHeader metadata,
        IReadOnlyList<string> columnHeaders,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default);

    Task<byte[]> GeneratePdfBytesAsync(
        ReportMetadataHeader metadata,
        IReadOnlyList<string> columnHeaders,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default);
}

public class ReportExportService : IReportExportService
{
    private static readonly char[] FormulaTriggerChars = ['=', '+', '-', '@', '\t', '\r'];

    public string SanitizeCellForSpreadsheet(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var trimmed = value.TrimStart();
        if (trimmed.Length > 0 && FormulaTriggerChars.Contains(trimmed[0]))
        {
            return "'" + value;
        }

        return value;
    }

    public string SanitizeFileName(string rawName, string extension)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(rawName.Length);
        foreach (var ch in rawName)
        {
            if (!invalid.Contains(ch) && (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-'))
            {
                sb.Append(ch);
            }
            else if (ch == ' ')
            {
                sb.Append('_');
            }
        }

        var cleanBase = sb.Length > 0 ? sb.ToString() : "Astra_Report";
        var ext = extension.StartsWith('.') ? extension : "." + extension;
        return $"{cleanBase}{ext}";
    }

    public async Task<byte[]> GenerateExcelBytesAsync(
        ReportMetadataHeader metadata,
        IReadOnlyList<string> columnHeaders,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default)
    {
        using var ms = new MemoryStream();
        await WriteExcelToStreamAsync(ms, metadata, columnHeaders, rows, cancellationToken);
        return ms.ToArray();
    }

    public async Task WriteExcelToStreamAsync(
        Stream outputStream,
        ReportMetadataHeader metadata,
        IReadOnlyList<string> columnHeaders,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default)
    {
        using var archive = new ZipArchive(outputStream, ZipArchiveMode.Create, leaveOpen: true);

        // 1. [Content_Types].xml
        await WriteZipTextEntryAsync(archive, "[Content_Types].xml", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
  <Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml""/>
  <Default Extension=""xml"" ContentType=""application/xml""/>
  <Override PartName=""/xl/workbook.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml""/>
  <Override PartName=""/xl/worksheets/sheet1.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/>
  <Override PartName=""/xl/styles.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml""/>
</Types>", cancellationToken);

        // 2. _rels/.rels
        await WriteZipTextEntryAsync(archive, "_rels/.rels", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"" Target=""xl/workbook.xml""/>
</Relationships>", cancellationToken);

        // 3. xl/workbook.xml
        await WriteZipTextEntryAsync(archive, "xl/workbook.xml", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<workbook xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"" xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships"">
  <sheets>
    <sheet name=""Astra Report"" sheetId=""1"" r:id=""rId1""/>
  </sheets>
</workbook>", cancellationToken);

        // 4. xl/_rels/workbook.xml.rels
        await WriteZipTextEntryAsync(archive, "xl/_rels/workbook.xml.rels", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet1.xml""/>
  <Relationship Id=""rId2"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"" Target=""styles.xml""/>
</Relationships>", cancellationToken);

        // 5. xl/styles.xml (Style 0: Default, Style 1: Bold Header with Fill, Style 2: Wrapped Text Data Cell)
        await WriteZipTextEntryAsync(archive, "xl/styles.xml", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<styleSheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">
  <fonts count=""2"">
    <font><sz val=""11""/><name val=""Calibri""/></font>
    <font><b/><sz val=""11""/><name val=""Calibri""/></font>
  </fonts>
  <fills count=""3"">
    <fill><patternFill patternType=""none""/></fill>
    <fill><patternFill patternType=""gray125""/></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FFE2E8F0""/></patternFill></fill>
  </fills>
  <borders count=""1""><border><left/><right/><top/><bottom/><diagonal/></border></borders>
  <cellStyleXfs count=""1""><xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0""/></cellStyleXfs>
  <cellXfs count=""3"">
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0"" xfId=""0""/>
    <xf numFmtId=""0"" fontId=""1"" fillId=""2"" borderId=""0"" xfId=""0"" applyFont=""1"" applyFill=""1""/>
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0"" xfId=""0"" applyAlignment=""1""><alignment wrapText=""1"" vertical=""top""/></xf>
  </cellXfs>
</styleSheet>", cancellationToken);

        // 6. Stream xl/worksheets/sheet1.xml directly via XmlWriter (supports 10,000+ rows with minimal memory)
        var sheetEntry = archive.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Fastest);
        await using var sheetStream = sheetEntry.Open();
        await using var xml = XmlWriter.Create(sheetStream, new XmlWriterSettings
        {
            Async = true,
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = false
        });

        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        await xml.WriteStartDocumentAsync(standalone: true);
        await xml.WriteStartElementAsync(null, "worksheet", ns);

        // Frozen header row (freeze top 6 rows: 4 metadata rows + 1 spacer + row 6 column headers)
        await xml.WriteStartElementAsync(null, "sheetViews", ns);
        await xml.WriteStartElementAsync(null, "sheetView", ns);
        await xml.WriteAttributeStringAsync(null, "workbookViewId", null, "0");
        await xml.WriteStartElementAsync(null, "pane", ns);
        await xml.WriteAttributeStringAsync(null, "ySplit", null, "6");
        await xml.WriteAttributeStringAsync(null, "topLeftCell", null, "A7");
        await xml.WriteAttributeStringAsync(null, "activePane", null, "bottomLeft");
        await xml.WriteAttributeStringAsync(null, "state", null, "frozen");
        await xml.WriteEndElementAsync(); // pane
        await xml.WriteEndElementAsync(); // sheetView
        await xml.WriteEndElementAsync(); // sheetViews

        // Configured Column Widths
        int colCount = Math.Max(2, columnHeaders.Count);
        await xml.WriteStartElementAsync(null, "cols", ns);
        for (int c = 1; c <= colCount; c++)
        {
            await xml.WriteStartElementAsync(null, "col", ns);
            await xml.WriteAttributeStringAsync(null, "min", null, c.ToString(CultureInfo.InvariantCulture));
            await xml.WriteAttributeStringAsync(null, "max", null, c.ToString(CultureInfo.InvariantCulture));
            await xml.WriteAttributeStringAsync(null, "width", null, "24");
            await xml.WriteAttributeStringAsync(null, "customWidth", null, "1");
            await xml.WriteEndElementAsync();
        }
        await xml.WriteEndElementAsync(); // cols

        await xml.WriteStartElementAsync(null, "sheetData", ns);

        // Metadata Header Block (Rows 1 to 5)
        await WriteExcelRowAsync(xml, ns, 1, ["Report Title", metadata.ReportTitle], styleIndex: 1);
        await WriteExcelRowAsync(xml, ns, 2, ["Generated Timestamp", metadata.GeneratedAtDisplay], styleIndex: 2);
        await WriteExcelRowAsync(xml, ns, 3, ["Generated By", metadata.GeneratedBy], styleIndex: 2);
        await WriteExcelRowAsync(xml, ns, 4, ["Applied Filters", metadata.AppliedFiltersSummary], styleIndex: 2);
        await WriteExcelRowAsync(xml, ns, 5, ["Total Rows", metadata.TotalRowsCount.ToString(CultureInfo.InvariantCulture)], styleIndex: 2);

        // Row 6: Column Headers
        await WriteExcelRowAsync(xml, ns, 6, columnHeaders, styleIndex: 1);

        // Row 7+: Data Rows (streamed)
        int currentRow = 7;
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WriteExcelRowAsync(xml, ns, currentRow++, row, styleIndex: 2);
        }

        await xml.WriteEndElementAsync(); // sheetData
        await xml.WriteEndElementAsync(); // worksheet
        await xml.WriteEndDocumentAsync();
        await xml.FlushAsync();
    }

    private async Task WriteExcelRowAsync(
        XmlWriter xml,
        string ns,
        int rowNumber,
        IReadOnlyList<string> values,
        int styleIndex)
    {
        await xml.WriteStartElementAsync(null, "row", ns);
        await xml.WriteAttributeStringAsync(null, "r", null, rowNumber.ToString(CultureInfo.InvariantCulture));

        for (int i = 0; i < values.Count; i++)
        {
            string cellRef = GetExcelColumnName(i + 1) + rowNumber.ToString(CultureInfo.InvariantCulture);
            string safeVal = SanitizeCellForSpreadsheet(values[i]);

            await xml.WriteStartElementAsync(null, "c", ns);
            await xml.WriteAttributeStringAsync(null, "r", null, cellRef);
            await xml.WriteAttributeStringAsync(null, "t", null, "inlineStr");
            await xml.WriteAttributeStringAsync(null, "s", null, styleIndex.ToString(CultureInfo.InvariantCulture));

            await xml.WriteStartElementAsync(null, "is", ns);
            await xml.WriteStartElementAsync(null, "t", ns);
            if (safeVal.StartsWith(' ') || safeVal.EndsWith(' '))
            {
                await xml.WriteAttributeStringAsync("xml", "space", null, "preserve");
            }
            await xml.WriteStringAsync(safeVal);
            await xml.WriteEndElementAsync(); // t
            await xml.WriteEndElementAsync(); // is
            await xml.WriteEndElementAsync(); // c
        }

        await xml.WriteEndElementAsync(); // row
    }

    private static string GetExcelColumnName(int columnNumber)
    {
        var dividend = columnNumber;
        var colName = string.Empty;
        while (dividend > 0)
        {
            var modulo = (dividend - 1) % 26;
            colName = Convert.ToChar(65 + modulo) + colName;
            dividend = (dividend - modulo) / 26;
        }
        return colName;
    }

    private static async Task WriteZipTextEntryAsync(
        ZipArchive archive,
        string entryPath,
        string content,
        CancellationToken cancellationToken)
    {
        var entry = archive.CreateEntry(entryPath, CompressionLevel.Fastest);
        await using var stream = entry.Open();
        var bytes = Encoding.UTF8.GetBytes(content);
        await stream.WriteAsync(bytes, cancellationToken);
    }

    public async Task<byte[]> GeneratePdfBytesAsync(
        ReportMetadataHeader metadata,
        IReadOnlyList<string> columnHeaders,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default)
    {
        using var ms = new MemoryStream();
        await WritePdfToStreamAsync(ms, metadata, columnHeaders, rows, cancellationToken);
        return ms.ToArray();
    }

    /// <summary>
    /// Streams a valid, standards-compliant PDF 1.4 document with report metadata,
    /// column headers, wrapped/formatted data rows, and pagination.
    /// </summary>
    public async Task WritePdfToStreamAsync(
        Stream outputStream,
        ReportMetadataHeader metadata,
        IReadOnlyList<string> columnHeaders,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default)
    {
        // Build text lines for PDF pages (Landscape Letter 792x612 pt, ~40 lines per page)
        var allLines = new List<string>
        {
            $"ASTRA GOVERNANCE PORTAL - {metadata.ReportTitle.ToUpperInvariant()}",
            $"Generated At: {metadata.GeneratedAtDisplay} | Generated By: {metadata.GeneratedBy}",
            $"Applied Filters: {metadata.AppliedFiltersSummary} | Total Rows: {metadata.TotalRowsCount}",
            new string('-', 115),
            string.Join(" | ", columnHeaders),
            new string('-', 115)
        };

        int dataRowCount = 0;
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sanitizedCells = row.Select(c => SanitizeCellForSpreadsheet(c).Replace('\r', ' ').Replace('\n', ' '));
            allLines.Add(string.Join(" | ", sanitizedCells));
            dataRowCount++;
        }

        if (dataRowCount == 0)
        {
            allLines.Add("(No data rows matched the applied report filters)");
        }

        const int linesPerPage = 42;
        var pages = new List<List<string>>();
        for (int i = 0; i < allLines.Count; i += linesPerPage)
        {
            pages.Add(allLines.GetRange(i, Math.Min(linesPerPage, allLines.Count - i)));
        }

        if (pages.Count == 0)
        {
            pages.Add(new List<string> { metadata.ReportTitle });
        }

        // Write valid PDF 1.4 objects
        using var pdfBuffer = new MemoryStream();
        var offsets = new List<long>();

        void WriteRaw(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            pdfBuffer.Write(bytes, 0, bytes.Length);
        }

        WriteRaw("%PDF-1.4\n");

        // Object 1: Catalog
        offsets.Add(pdfBuffer.Position);
        WriteRaw("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        // Object 2: Pages container
        // Font is Object 3; Page k is Object (4 + 2*k), Content k is Object (5 + 2*k)
        var kidsRefs = string.Join(" ", Enumerable.Range(0, pages.Count).Select(i => $"{4 + i * 2} 0 R"));
        offsets.Add(pdfBuffer.Position);
        WriteRaw($"2 0 obj\n<< /Type /Pages /Kids [{kidsRefs}] /Count {pages.Count} >>\nendobj\n");

        // Object 3: Helvetica Font
        offsets.Add(pdfBuffer.Position);
        WriteRaw("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n");

        for (int p = 0; p < pages.Count; p++)
        {
            int pageObjId = 4 + p * 2;
            int contentObjId = 5 + p * 2;

            var contentSb = new StringBuilder();
            contentSb.Append("BT\n/F1 8 Tf\n36 570 Td\n12 TL\n");
            foreach (var line in pages[p])
            {
                string escaped = EscapePdfString(line);
                contentSb.Append($"({escaped}) Tj T*\n");
            }
            contentSb.Append($"(Page {p + 1} of {pages.Count}) Tj\nET\n");
            var streamText = contentSb.ToString();
            var streamByteLen = Encoding.UTF8.GetByteCount(streamText);

            offsets.Add(pdfBuffer.Position);
            WriteRaw($"{pageObjId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 792 612] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentObjId} 0 R >>\nendobj\n");

            offsets.Add(pdfBuffer.Position);
            WriteRaw($"{contentObjId} 0 obj\n<< /Length {streamByteLen} >>\nstream\n{streamText}endstream\nendobj\n");
        }

        long xrefOffset = pdfBuffer.Position;
        int totalObjects = offsets.Count + 1;
        WriteRaw($"xref\n0 {totalObjects}\n0000000000 65535 f \n");
        foreach (var off in offsets)
        {
            WriteRaw($"{off:D10} 00000 n \n");
        }

        WriteRaw($"trailer\n<< /Size {totalObjects} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");

        pdfBuffer.Position = 0;
        await pdfBuffer.CopyToAsync(outputStream, cancellationToken);
    }

    private static string EscapePdfString(string input)
    {
        return input
            .Replace("\\", "\\\\")
            .Replace("(", "\\(")
            .Replace(")", "\\)");
    }
}

public interface IReportService
{
    Task<ProjectStatusReportViewModel> BuildProjectStatusReportAsync(
        ProjectStatusReportFilter filter,
        string generatedBy,
        CancellationToken cancellationToken = default);

    Task<TeamAllocationReportViewModel> BuildTeamAllocationReportAsync(
        TeamAllocationReportFilter filter,
        string generatedBy,
        CancellationToken cancellationToken = default);

    Task<ClientProjectReportViewModel> BuildClientProjectReportAsync(
        ClientProjectReportFilter filter,
        string generatedBy,
        CancellationToken cancellationToken = default);

    Task<ReassignmentHistoryReportViewModel> BuildReassignmentHistoryReportAsync(
        ReassignmentHistoryReportFilter filter,
        string generatedBy,
        CancellationToken cancellationToken = default);
}

public class ReportService : IReportService
{
    private readonly ApplicationDbContext _context;
    private readonly IProjectHealthService _healthService;

    public ReportService(ApplicationDbContext context, IProjectHealthService healthService)
    {
        _context = context;
        _healthService = healthService;
    }

    public async Task<ProjectStatusReportViewModel> BuildProjectStatusReportAsync(
        ProjectStatusReportFilter filter,
        string generatedBy,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Projects
            .Include(p => p.Lead)
            .Include(p => p.ProjectClients)
                .ThenInclude(pc => pc.Client)
            .Include(p => p.Milestones)
            .Include(p => p.Tasks)
            .AsNoTracking()
            .AsQueryable();

        if (!filter.IncludeArchived)
        {
            query = query.Where(p => !p.IsArchived);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(p => p.Status == filter.Status.Value);
        }

        if (filter.Priority.HasValue)
        {
            query = query.Where(p => p.Priority == filter.Priority.Value);
        }

        if (filter.ClientId.HasValue)
        {
            query = query.Where(p => p.ProjectClients.Any(pc => pc.ClientId == filter.ClientId.Value));
        }

        if (filter.LeadId.HasValue)
        {
            query = query.Where(p => p.LeadId == filter.LeadId.Value);
        }

        var projects = await query.OrderBy(p => p.Code).ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var rows = new List<ProjectStatusReportRow>();
        foreach (var p in projects)
        {
            var health = _healthService.EvaluateProjectHealth(p, today);

            if (!string.IsNullOrWhiteSpace(filter.HealthFilter))
            {
                if (filter.HealthFilter.Equals("Overdue", StringComparison.OrdinalIgnoreCase) && !health.IsOverdue)
                    continue;
                if (filter.HealthFilter.Equals("AtRisk", StringComparison.OrdinalIgnoreCase) && !health.IsAtRisk)
                    continue;
                if (filter.HealthFilter.Equals("OnTrack", StringComparison.OrdinalIgnoreCase) && (health.IsOverdue || health.IsAtRisk))
                    continue;
            }

            var clientsStr = p.ProjectClients.Count > 0
                ? string.Join(", ", p.ProjectClients.Select(pc => pc.Client.Name).OrderBy(n => n))
                : "Internal";

            rows.Add(new ProjectStatusReportRow
            {
                ProjectId = p.Id,
                Code = p.Code,
                Name = p.Name,
                Clients = clientsStr,
                LeadName = p.Lead?.Name ?? "Unassigned",
                Status = p.Status,
                Priority = p.Priority,
                ProgressPercent = p.ProgressPercent,
                StartDate = p.StartDate,
                PlannedEndDate = p.PlannedEndDate,
                ActualEndDate = p.ActualEndDate,
                IsOverdue = health.IsOverdue,
                DaysOverdue = health.DaysOverdue,
                IsAtRisk = health.IsAtRisk,
                AtRiskDetails = health.IsAtRisk ? string.Join("; ", health.AtRiskReasons) : "None"
            });
        }

        var filterParts = new List<string>();
        if (filter.Status.HasValue) filterParts.Add($"Status={filter.Status}");
        if (filter.Priority.HasValue) filterParts.Add($"Priority={filter.Priority}");
        if (filter.ClientId.HasValue) filterParts.Add($"ClientId={filter.ClientId}");
        if (filter.LeadId.HasValue) filterParts.Add($"LeadId={filter.LeadId}");
        if (!string.IsNullOrWhiteSpace(filter.HealthFilter)) filterParts.Add($"Health={filter.HealthFilter}");
        filterParts.Add($"IncludeArchived={filter.IncludeArchived}");

        var displayTime = _healthService.ConvertUtcToDisplayTime(DateTime.UtcNow);

        var clients = await _context.Clients.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString(), filter.ClientId == c.Id))
            .ToListAsync(cancellationToken);

        var leads = await _context.Users.AsNoTracking()
            .Where(u => _context.Projects.Any(p => p.LeadId == u.Id))
            .OrderBy(u => u.Name)
            .Select(u => new SelectListItem(u.Name, u.Id.ToString(), filter.LeadId == u.Id))
            .ToListAsync(cancellationToken);

        return new ProjectStatusReportViewModel
        {
            Metadata = new ReportMetadataHeader(
                ReportKey: "ProjectStatus",
                ReportTitle: "Project Status & Health Report",
                GeneratedAtDisplay: $"{displayTime:yyyy-MM-dd HH:mm:ss} ({_healthService.Options.DisplayTimeZone})",
                GeneratedBy: generatedBy,
                AppliedFiltersSummary: string.Join(", ", filterParts),
                TotalRowsCount: rows.Count),
            Filter = filter,
            Rows = rows,
            OverdueCount = rows.Count(r => r.IsOverdue),
            AtRiskCount = rows.Count(r => r.IsAtRisk),
            CompletedCount = rows.Count(r => r.Status == ProjectStatus.Completed),
            Clients = clients,
            Leads = leads
        };
    }

    public async Task<TeamAllocationReportViewModel> BuildTeamAllocationReportAsync(
        TeamAllocationReportFilter filter,
        string generatedBy,
        CancellationToken cancellationToken = default)
    {
        var query = _context.ProjectAssignments
            .Include(pa => pa.Project)
            .Include(pa => pa.User)
            .Include(pa => pa.RoleOnProject)
            .AsNoTracking()
            .AsQueryable();

        if (filter.ProjectId.HasValue)
        {
            query = query.Where(pa => pa.ProjectId == filter.ProjectId.Value);
        }

        if (filter.EmployeeId.HasValue)
        {
            query = query.Where(pa => pa.UserId == filter.EmployeeId.Value);
        }

        if (filter.RoleId.HasValue)
        {
            query = query.Where(pa => pa.RoleOnProjectId == filter.RoleId.Value);
        }

        if (filter.ActiveOnly)
        {
            query = query.Where(pa => pa.EndDate == null);
        }

        if (filter.FromDate.HasValue)
        {
            query = query.Where(pa => pa.EndDate == null || pa.EndDate >= filter.FromDate.Value);
        }

        if (filter.ToDate.HasValue)
        {
            query = query.Where(pa => pa.StartDate <= filter.ToDate.Value);
        }

        var assignments = await query
            .OrderBy(pa => pa.Project.Code)
            .ThenBy(pa => pa.EndDate != null)
            .ThenBy(pa => pa.User.Name)
            .ToListAsync(cancellationToken);

        var rows = assignments.Select(pa => new TeamAllocationReportRow
        {
            ProjectId = pa.ProjectId,
            ProjectCode = pa.Project.Code,
            ProjectName = pa.Project.Name,
            EmployeeId = pa.UserId,
            EmployeeName = pa.User.Name,
            Department = pa.User.Department,
            RoleOnProject = pa.RoleOnProject.Name,
            StartDate = pa.StartDate,
            EndDate = pa.EndDate
        }).ToList();

        var filterParts = new List<string>();
        if (filter.ProjectId.HasValue) filterParts.Add($"ProjectId={filter.ProjectId}");
        if (filter.EmployeeId.HasValue) filterParts.Add($"EmployeeId={filter.EmployeeId}");
        if (filter.RoleId.HasValue) filterParts.Add($"RoleId={filter.RoleId}");
        if (filter.ActiveOnly) filterParts.Add("ActiveOnly=True");
        if (filter.FromDate.HasValue) filterParts.Add($"From={filter.FromDate:yyyy-MM-dd}");
        if (filter.ToDate.HasValue) filterParts.Add($"To={filter.ToDate:yyyy-MM-dd}");
        if (filterParts.Count == 0) filterParts.Add("All Allocations");

        var displayTime = _healthService.ConvertUtcToDisplayTime(DateTime.UtcNow);

        var projects = await _context.Projects.AsNoTracking().OrderBy(p => p.Code)
            .Select(p => new SelectListItem($"{p.Code} — {p.Name}", p.Id.ToString(), filter.ProjectId == p.Id))
            .ToListAsync(cancellationToken);

        var employees = await _context.Users.AsNoTracking().OrderBy(u => u.Name)
            .Select(u => new SelectListItem($"{u.Name} ({u.Department})", u.Id.ToString(), filter.EmployeeId == u.Id))
            .ToListAsync(cancellationToken);

        var roles = await _context.ProjectRoles.AsNoTracking().OrderBy(r => r.Name)
            .Select(r => new SelectListItem(r.Name, r.Id.ToString(), filter.RoleId == r.Id))
            .ToListAsync(cancellationToken);

        return new TeamAllocationReportViewModel
        {
            Metadata = new ReportMetadataHeader(
                ReportKey: "TeamAllocation",
                ReportTitle: "Team Allocation & Roster Report",
                GeneratedAtDisplay: $"{displayTime:yyyy-MM-dd HH:mm:ss} ({_healthService.Options.DisplayTimeZone})",
                GeneratedBy: generatedBy,
                AppliedFiltersSummary: string.Join(", ", filterParts),
                TotalRowsCount: rows.Count),
            Filter = filter,
            Rows = rows,
            ActiveAllocationsCount = rows.Count(r => r.IsActive),
            HistoricalAllocationsCount = rows.Count(r => !r.IsActive),
            Projects = projects,
            Employees = employees,
            Roles = roles
        };
    }

    public async Task<ClientProjectReportViewModel> BuildClientProjectReportAsync(
        ClientProjectReportFilter filter,
        string generatedBy,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Clients
            .Include(c => c.ProjectClients)
                .ThenInclude(pc => pc.Project)
                    .ThenInclude(p => p.Lead)
            .AsNoTracking()
            .AsQueryable();

        if (filter.ClientId.HasValue)
        {
            query = query.Where(c => c.Id == filter.ClientId.Value);
        }

        if (filter.ActiveClientsOnly)
        {
            query = query.Where(c => c.IsActive);
        }

        var clients = await query.OrderBy(c => c.Name).ToListAsync(cancellationToken);
        var rows = new List<ClientProjectReportRow>();

        foreach (var client in clients)
        {
            var linkedProjects = client.ProjectClients
                .Select(pc => pc.Project)
                .Where(p => !filter.ProjectStatus.HasValue || p.Status == filter.ProjectStatus.Value)
                .OrderBy(p => p.Code)
                .ToList();

            if (linkedProjects.Count == 0 && !filter.ProjectStatus.HasValue)
            {
                rows.Add(new ClientProjectReportRow
                {
                    ClientId = client.Id,
                    ClientName = client.Name,
                    ContactPerson = client.ContactPerson ?? "-",
                    ClientEmail = client.Email ?? "-",
                    IsClientActive = client.IsActive,
                    ProjectId = null,
                    ProjectCode = "No Linked Projects",
                    ProjectName = "-",
                    ProjectStatusText = "-",
                    LeadName = "-",
                    ProgressPercent = 0,
                    PlannedEndDate = null
                });
            }
            else
            {
                foreach (var p in linkedProjects)
                {
                    rows.Add(new ClientProjectReportRow
                    {
                        ClientId = client.Id,
                        ClientName = client.Name,
                        ContactPerson = client.ContactPerson ?? "-",
                        ClientEmail = client.Email ?? "-",
                        IsClientActive = client.IsActive,
                        ProjectId = p.Id,
                        ProjectCode = p.Code,
                        ProjectName = p.Name,
                        ProjectStatusText = p.Status.ToString(),
                        LeadName = p.Lead?.Name ?? "Unassigned",
                        ProgressPercent = p.ProgressPercent,
                        PlannedEndDate = p.PlannedEndDate
                    });
                }
            }
        }

        var filterParts = new List<string>();
        if (filter.ClientId.HasValue) filterParts.Add($"ClientId={filter.ClientId}");
        if (filter.ProjectStatus.HasValue) filterParts.Add($"ProjectStatus={filter.ProjectStatus}");
        if (filter.ActiveClientsOnly) filterParts.Add("ActiveClientsOnly=True");
        if (filterParts.Count == 0) filterParts.Add("All Clients & Linked Projects");

        var displayTime = _healthService.ConvertUtcToDisplayTime(DateTime.UtcNow);

        var clientOptions = await _context.Clients.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString(), filter.ClientId == c.Id))
            .ToListAsync(cancellationToken);

        return new ClientProjectReportViewModel
        {
            Metadata = new ReportMetadataHeader(
                ReportKey: "ClientProjects",
                ReportTitle: "Client Portfolio & Project Engagement Report",
                GeneratedAtDisplay: $"{displayTime:yyyy-MM-dd HH:mm:ss} ({_healthService.Options.DisplayTimeZone})",
                GeneratedBy: generatedBy,
                AppliedFiltersSummary: string.Join(", ", filterParts),
                TotalRowsCount: rows.Count),
            Filter = filter,
            Rows = rows,
            DistinctClientsCount = rows.Select(r => r.ClientId).Distinct().Count(),
            LinkedProjectsCount = rows.Where(r => r.ProjectId.HasValue).Select(r => r.ProjectId!.Value).Distinct().Count(),
            Clients = clientOptions
        };
    }

    public async Task<ReassignmentHistoryReportViewModel> BuildReassignmentHistoryReportAsync(
        ReassignmentHistoryReportFilter filter,
        string generatedBy,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Reassignments
            .Include(r => r.User)
            .Include(r => r.FromProject)
            .Include(r => r.ToProject)
            .Include(r => r.RoleOnNewProject)
            .Include(r => r.PerformedBy)
            .AsNoTracking()
            .AsQueryable();

        if (filter.EmployeeId.HasValue)
        {
            query = query.Where(r => r.UserId == filter.EmployeeId.Value);
        }

        if (filter.ProjectId.HasValue)
        {
            query = query.Where(r => r.FromProjectId == filter.ProjectId.Value || r.ToProjectId == filter.ProjectId.Value);
        }

        if (filter.PerformedById.HasValue)
        {
            query = query.Where(r => r.PerformedById == filter.PerformedById.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.OperationType))
        {
            query = filter.OperationType.ToLowerInvariant() switch
            {
                "move" => query.Where(r => r.FromProjectId != null && r.ToProjectId != null),
                "add" => query.Where(r => r.FromProjectId == null && r.ToProjectId != null),
                "remove" => query.Where(r => r.FromProjectId != null && r.ToProjectId == null),
                _ => query
            };
        }

        if (filter.FromDate.HasValue)
        {
            query = query.Where(r => r.EffectiveDate >= filter.FromDate.Value);
        }

        if (filter.ToDate.HasValue)
        {
            query = query.Where(r => r.EffectiveDate <= filter.ToDate.Value);
        }

        var reassignments = await query
            .OrderByDescending(r => r.EffectiveDate)
            .ThenByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);

        var rows = reassignments.Select(r =>
        {
            var op = r.FromProjectId.HasValue && r.ToProjectId.HasValue ? "Move"
                : (!r.FromProjectId.HasValue && r.ToProjectId.HasValue ? "Add" : "Remove");

            return new ReassignmentHistoryReportRow
            {
                ReassignmentId = r.Id,
                EmployeeId = r.UserId,
                EmployeeName = r.User.Name,
                Department = r.User.Department,
                Operation = op,
                FromProject = r.FromProject != null ? $"{r.FromProject.Code} — {r.FromProject.Name}" : "None",
                ToProject = r.ToProject != null ? $"{r.ToProject.Code} — {r.ToProject.Name}" : "None",
                NewRole = r.RoleOnNewProject?.Name ?? "-",
                EffectiveDate = r.EffectiveDate,
                Reason = r.Reason,
                TasksHandling = $"{r.TasksHandling} ({r.OpenTasksAffectedCount} task(s))",
                PerformedByName = r.PerformedBy.Name,
                RecordedAtDisplay = $"{_healthService.ConvertUtcToDisplayTime(r.CreatedAt):yyyy-MM-dd HH:mm}"
            };
        }).ToList();

        var filterParts = new List<string>();
        if (filter.EmployeeId.HasValue) filterParts.Add($"EmployeeId={filter.EmployeeId}");
        if (filter.ProjectId.HasValue) filterParts.Add($"ProjectId={filter.ProjectId}");
        if (filter.PerformedById.HasValue) filterParts.Add($"PerformedById={filter.PerformedById}");
        if (!string.IsNullOrWhiteSpace(filter.OperationType)) filterParts.Add($"Operation={filter.OperationType}");
        if (filter.FromDate.HasValue) filterParts.Add($"From={filter.FromDate:yyyy-MM-dd}");
        if (filter.ToDate.HasValue) filterParts.Add($"To={filter.ToDate:yyyy-MM-dd}");
        if (filterParts.Count == 0) filterParts.Add("All Reassignments");

        var displayTime = _healthService.ConvertUtcToDisplayTime(DateTime.UtcNow);

        var employees = await _context.Users.AsNoTracking().OrderBy(u => u.Name)
            .Select(u => new SelectListItem($"{u.Name} ({u.Department})", u.Id.ToString(), filter.EmployeeId == u.Id))
            .ToListAsync(cancellationToken);

        var projects = await _context.Projects.AsNoTracking().OrderBy(p => p.Code)
            .Select(p => new SelectListItem($"{p.Code} — {p.Name}", p.Id.ToString(), filter.ProjectId == p.Id))
            .ToListAsync(cancellationToken);

        var operators = await _context.Users.AsNoTracking()
            .Where(u => _context.Reassignments.Any(r => r.PerformedById == u.Id))
            .OrderBy(u => u.Name)
            .Select(u => new SelectListItem(u.Name, u.Id.ToString(), filter.PerformedById == u.Id))
            .ToListAsync(cancellationToken);

        return new ReassignmentHistoryReportViewModel
        {
            Metadata = new ReportMetadataHeader(
                ReportKey: "ReassignmentHistory",
                ReportTitle: "Staff Reassignment & Mobility History Report",
                GeneratedAtDisplay: $"{displayTime:yyyy-MM-dd HH:mm:ss} ({_healthService.Options.DisplayTimeZone})",
                GeneratedBy: generatedBy,
                AppliedFiltersSummary: string.Join(", ", filterParts),
                TotalRowsCount: rows.Count),
            Filter = filter,
            Rows = rows,
            Employees = employees,
            Projects = projects,
            Operators = operators
        };
    }
}
