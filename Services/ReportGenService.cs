using ClosedXML.Excel;
using ClosedXML.Excel.Drawings;
using SmartMeterReadingDash.Models.Dashboard;

namespace SmartMeterReadingDash.Services
{
    public class ReportGenService
    {
        private readonly Dashboard _dashboard;
        private readonly ILogger<ReportGenService> _logger;

        public ReportGenService(Dashboard dashboard, ILogger<ReportGenService> logger)
        {
            _dashboard = dashboard;
            _logger = logger;
        }

        private static class Palette
        {
            public static readonly XLColor Navy = XLColor.FromHtml("#003B7A");
            public static readonly XLColor Blue = XLColor.FromHtml("#0066CC");
            public static readonly XLColor LightBlue = XLColor.FromHtml("#EAF4FF");
            public static readonly XLColor Green = XLColor.FromHtml("#149447");
            public static readonly XLColor LightGreen = XLColor.FromHtml("#EAF8EF");
            public static readonly XLColor Red = XLColor.FromHtml("#D71920");
            public static readonly XLColor LightRed = XLColor.FromHtml("#FDECEC");
            public static readonly XLColor Orange = XLColor.FromHtml("#F39C12");
            public static readonly XLColor LightOrange = XLColor.FromHtml("#FFF5E3");
            public static readonly XLColor Dark = XLColor.FromHtml("#243447");
            public static readonly XLColor Grey = XLColor.FromHtml("#64748B");
            public static readonly XLColor LightGrey = XLColor.FromHtml("#F1F5F9");
            public static readonly XLColor Border = XLColor.FromHtml("#CBD5E1");
            public static readonly XLColor White = XLColor.White;
            public static readonly XLColor Black = XLColor.FromHtml("#0F172A");
        }

        private const string BodyFont = "Aptos";

        public async Task<DashboardReport> GenerateReportAsync(string readingMonth, UserAccessScope userScope)
        {
            if (string.IsNullOrWhiteSpace(readingMonth))
            {
                throw new ArgumentException("Reading month is required.", nameof(readingMonth));
            }

            if (userScope == null)
            {
                throw new ArgumentNullException(nameof(userScope));
            }

            try
            {
                bool isSuperAdmin = userScope.IsSuperAdmin;
                string company = userScope.Company?.Trim().ToUpperInvariant() ?? "";

                bool showBrpl = isSuperAdmin || company == "BRPL";
                bool showBypl = false;

                if (!showBrpl)
                {
                    throw new UnauthorizedAccessException($"Invalid company scope for BRPL report: {company}");
                }

                TotalMeterSummary? meterSummary = null;
                MeterReceivedSummary? brplReceived = null;
                List<MeterDownloadDetailedSummary>? brplFailed = null;
                List<HesDownloadMeter>? brplDownloaded = null;
                List<CMRIDownload>? cmriDownloads = null;
                List<BilledMeterReport>? billedMeterData = null;

                // BYPL report data intentionally disabled.
                // TotalMeterSummaryBypl? meterSummaryBypl = null;
                // List<MeterReceivedSummaryBypl>? byplReceived = null;
                // List<MeterDownloadDetailedSummaryBypl>? byplFailed = null;
                // List<HesDownloadMeterBypl>? byplDownloaded = null;

                if (showBrpl)
                {
                    meterSummary = _dashboard.GetMeterSummary(readingMonth, userScope);

                    brplReceived = _dashboard.GetMeterReceivedDownloadSummary(readingMonth, userScope);

                    brplFailed = _dashboard.MeterDetailedSummary(readingMonth, userScope);

                    brplDownloaded = _dashboard.HesDownloadMeterList(readingMonth, userScope);

                    // CMRI billing-meter records for the selected reading month.
                    cmriDownloads = _dashboard.GetCMRIDownload(readingMonth, userScope)
                        ?? new List<CMRIDownload>();
                    billedMeterData = _dashboard.GetBilledMeterReport(readingMonth, userScope)
                     ?? new List<BilledMeterReport>();
                }

                /*
                // BYPL DATA DISABLED
                if (showBypl)
                {
                    meterSummaryBypl = _dashboard.GetByplTotalMeterSummary(readingMonth, userScope);
                    byplReceived = _dashboard.GetMeterReceivedSummaryBypl(readingMonth, userScope);
                    byplFailed = _dashboard.GetMeterDownloadDetailedSummaryBypl(readingMonth, userScope);
                    byplDownloaded = _dashboard.GetHesDownloadBypl(readingMonth, userScope);
                }
                */

                using var workbook = new XLWorkbook();

                CreateDashboardSheet(workbook, readingMonth, meterSummary, brplReceived, cmriDownloads ?? new List<CMRIDownload>(), userScope);

                // BRPL

                if (showBrpl)
                {
                    CreateBrplDownloadedSheet(workbook, brplDownloaded ?? new List<HesDownloadMeter>());
                    CreateBrplFailedSheet(workbook, brplFailed ?? new List<MeterDownloadDetailedSummary>());
                    CreateCmriDownloadSheet(workbook, cmriDownloads ?? new List<CMRIDownload>());
                    CreateBilledDataSheet(workbook, billedMeterData ?? new List<BilledMeterReport>());
                    CreateMeterMakeCycleSummarySheet( workbook,  brplDownloaded ?? new List<HesDownloadMeter>(),  brplFailed ?? new List<MeterDownloadDetailedSummary>(), cmriDownloads ?? new List<CMRIDownload>());
                    // CMRI Summary sheet/report intentionally disabled.
                    //CreateCmriSummarySheet(workbook, cmriDownloads ?? new List<CMRIDownload>());
                }


                /*
                // BYPL SHEETS DISABLED
                if (showBypl)
                {
                    CreateByplDownloadedSheet(workbook, byplDownloaded ?? new List<HesDownloadMeterBypl>());
                    CreateByplFailedSheet(workbook, byplFailed ?? new List<MeterDownloadDetailedSummaryBypl>());
                }
                */

                var dashboardSheet = workbook.Worksheets.Worksheet("Dashboard");
                dashboardSheet.SetTabActive();
                dashboardSheet.Position = 1;

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                byte[] fileBytes = stream.ToArray();


                var safeMonth = readingMonth
                        .Replace(",", "_")
                        .Replace("/", "_")
                        .Replace("\\", "_")
                        .Replace(" ", "");

                var companySuffix = "BRPL";
                var fileName = $"Smart_Meter_Reading_Dashboard_{companySuffix}_{safeMonth}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return new DashboardReport
                {
                    FileBytes = fileBytes,
                    FileName = fileName,
                    ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Dashboard report generation failed for reading month {ReadingMonth}", readingMonth);
                throw;
            }
        }

        private void CreateDashboardSheet(XLWorkbook workbook, string readingMonth, TotalMeterSummary? brplMeter, MeterReceivedSummary? brplReceived, List<CMRIDownload> cmriDownloads, UserAccessScope scope)
        {
            var ws = workbook.Worksheets.Add("Dashboard");

            bool isSuperAdmin = scope.IsSuperAdmin;
            string company = scope.Company?.Trim().ToUpperInvariant() ?? "";

            // BRPL ONLY
            bool showBrpl = true;
            bool showBypl = false;

            var brplDepartment = _dashboard.GetDepartmentSummary(readingMonth, scope) ?? new();

            var brplFailureReasons = _dashboard.FailureReasonCounts(readingMonth, scope) ?? new();

            var cmriCountsByDepartment = (cmriDownloads ?? new List<CMRIDownload>())
                .GroupBy(x => string.IsNullOrWhiteSpace(x.Department)
                    ? "Unassigned"
                    : x.Department.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

            int totalCmriRecords = cmriDownloads?.Count ?? 0;

            ws.TabColor = Palette.Blue;
            ws.ShowGridLines = false;
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.Margins.Top = 0.15;
            ws.PageSetup.Margins.Bottom = 0.15;
            ws.PageSetup.Margins.Left = 0.15;
            ws.PageSetup.Margins.Right = 0.15;
            ws.PageSetup.FitToPages(1, 0);

            ws.Column("A").Width = 2;
            ws.Column("B").Width = 16;
            ws.Column("C").Width = 14;
            ws.Column("D").Width = 14;
            ws.Column("E").Width = 14;
            ws.Column("F").Width = 14;
            ws.Column("G").Width = 14;
            ws.Column("H").Width = 14;
            ws.Column("I").Width = 14;
            ws.Column("J").Width = 14;
            ws.Column("K").Width = 14;
            ws.Column("L").Width = 14;
            ws.Column("M").Width = 14;
            ws.Column("N").Width = 14;
            ws.Column("O").Width = 14;
            ws.Column("P").Width = 14;
            ws.Column("Q").Width = 14;
            ws.Column("R").Width = 14;
            ws.Column("S").Width = 14;

            ws.Range("B1:S250")
                .Style
                .Font
                .FontColor = Palette.Dark;

            // TITLE

            ws.Range("B2:L4").Merge();

            ws.Cell("B2").Value = "RCM - SMART METER READING DASHBOARD";

            ws.Range("B2:L4").Style.Fill.BackgroundColor = Palette.Navy;

            ws.Range("B2:L4").Style.Font.FontColor = Palette.White;

            ws.Range("B2:L4").Style.Font.Bold = true;

            ws.Range("B2:L4").Style.Font.FontSize = 17;

            // CENTER TITLE
            ws.Range("B2:L4").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ws.Range("B2:L4").Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            // IMPORTANT: remove indentation
            ws.Range("B2:L4").Style.Alignment.Indent = 0;

            ws.Range("B2:L4").Style.Border.BottomBorder = XLBorderStyleValues.Medium;

            ws.Range("B2:L4").Style.Border.BottomBorderColor = Palette.Blue;

            // Make the merged title area taller
            ws.Row(2).Height = 20;
            ws.Row(3).Height = 20;
            ws.Row(4).Height = 20;


            string logoPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "bses-logo.png");

            if (System.IO.File.Exists(logoPath))
            {
                var picture = ws.AddPicture(logoPath)
                    .WithPlacement(XLPicturePlacement.FreeFloating)
                    .WithSize(70, 60); //logo size

                picture.MoveTo(ws.Cell("B2"), 5, 4);
            }

            ws.Range("B5:L5").Merge();
            ws.Cell("B5").Value = $"READING MONTH: {readingMonth}  |  " + $"REPORT GENERATED: {DateTime.Now:dd MMM yyyy HH:mm}";

            ws.Range("B5:M5")
                .Style
                .Font
                .FontColor = Palette.Grey;

            ws.Range("B5:M5")
                .Style
                .Font
                .FontSize = 9;

            ws.Range("B5:M5")
                .Style
                .Font
                .Italic = true;

            ws.Range("B5:M5")
                .Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Left;

            ws.Range("B5:M5")
                .Style
                .Alignment
                .Indent = 1;

            ws.Row(5).Height = 18;

            // READING OVERVIEW

            int brplTotal = brplReceived?.totalMetersCount ?? 0;
            int brplDownloaded = brplReceived?.hesDownloadCount ?? 0;
            int brplFailed = brplReceived?.manualForwardinCount ?? 0;
            int brplBilledMeter = brplReceived?.billedCount ?? 0;
            int brplBilledPendingCount = brplReceived?.billedPendingCount ?? 0;

            int totalMeters = brplTotal;
            int totalDownloaded = brplDownloaded;

            // CMRI downloads are included in the failed bucket as requested.
            int totalFailed = brplFailed;

            // HES download percentage.
            double downloadRate = totalMeters > 0
                ? (double)totalDownloaded / totalMeters
                : 0;

            // Combined failure percentage: HES failed + CMRI records.
            double failureRate = totalMeters > 0
                ? (double)totalFailed / totalMeters
                : 0;

            // CMRI percentage remains available in the department section.
            // CMRI KPI cards are intentionally disabled.
            // double cmriDownloadRate = totalMeters > 0
            //     ? (double)totalCmriRecords / totalMeters
            //     : 0;

            // Total download percentage represents HES downloads only.
            double totalDownloadRate = downloadRate;

            double totalBilledRate = totalMeters > 0 ? (double)brplBilledMeter / totalMeters : 0;
            double totalBilledPendingRate = totalMeters > 0 ? (double)brplBilledPendingCount / totalMeters : 0;

            WriteDashboardBanner(ws, 7, "READING OVERVIEW – BRPL", Palette.Navy, Palette.White);

            CreateModernKpiCard(ws, 8, 2, 3, "TOTAL METERS", totalMeters.ToString("#,##0"), Palette.Blue);
            CreateModernKpiCard(ws, 8, 4, 5, "HES DOWNLOADED", totalDownloaded.ToString("#,##0"), Palette.Green);
            CreateModernKpiCard(ws, 8, 6, 7, "HES FAILED", totalFailed.ToString("#,##0"), Palette.Red);
            CreateModernKpiCard(ws, 8, 8, 9, "TOTAL DOWNLOAD %", totalDownloadRate.ToString("0.0%"), Palette.Blue);
            //CreateModernKpiCard(ws, 8, 8, 9, "HES FAILED %", failureRate.ToString("0.0%"), Palette.Red);
            // CMRI RECORDS KPI intentionally disabled.
            // CreateModernKpiCard(ws, 8, 10, 11, "CMRI RECORDS", totalCmriRecords.ToString("#,##0"), Palette.Orange);
            // CMRI DOWNLOAD % KPI intentionally disabled.
            // CreateModernKpiCard(ws, 8, 12, 13, "CMRI DOWNLOAD %", cmriDownloadRate.ToString("0.0%"), Palette.Orange);

            CreateModernKpiCard(ws, 11, 2, 3, "TOTAL BILLED", brplBilledMeter.ToString("#,##0"), Palette.Green);
            CreateModernKpiCard(ws, 11, 4, 5, "PENDING BILLED", brplBilledPendingCount.ToString("#,##0"), Palette.Red);

            // Billing percentages are displayed directly below the billed counts.
            CreateModernKpiCard(ws, 11, 6, 7, "BILLED %", totalBilledRate.ToString("0.0%"), Palette.Green);
            CreateModernKpiCard(ws, 11, 8, 9, "PENDING BILLED %", totalBilledPendingRate.ToString("0.0%"), Palette.Red);

            const int analysisHeaderRow = 15;
            const int analysisSubHeaderRow = 16;
            const int tableHeaderRow = 17;

            WriteDashboardPanelHeader(ws, analysisHeaderRow, 2, 8, "DEPARTMENT PERFORMANCE", Palette.Navy, Palette.White);

            WriteDashboardPanelHeader(ws, analysisHeaderRow, 10, 14, "FAILURE ANALYSIS", Palette.Red, Palette.White);

            WriteDashboardPanelHeader(ws, analysisSubHeaderRow, 2, 8, "BRPL", Palette.Blue, Palette.White);

            WriteDashboardPanelHeader(ws, analysisSubHeaderRow, 10, 14, "FAILURE REASON BREAKDOWN", Palette.Red, Palette.White);

            SetCompactHeader(ws, tableHeaderRow, 2,
                new[]
                {
                    "DEPARTMENT",
                    "HES DOWNLOADED",
                    "HES FAILED",
                    "CMRI DOWNLOAD COUNT",
                    "CMRI DOWNLOAD %",
                    "TOTAL COUNT",
                    "TOTAL DOWNLOAD %"
                });

            // Failure table: J:N.
            SetCompactHeader(ws, tableHeaderRow, 10,
                new[]
                {
                    "FAILURE REASON",
                    "",
                    "",
                    "COUNT",
                    "FAILURE %"
                });

            // Merge the 3-column failure-reason header.
            ws.Range(tableHeaderRow, 10, tableHeaderRow, 12).Merge();

            ws.Cell(tableHeaderRow, 10).Value = "FAILURE REASON";

            // ============================================================
            // DEPARTMENT DATA
            // ============================================================
            int brplDeptRow = tableHeaderRow + 1;

            foreach (var item in brplDepartment)
            {
                string departmentKey = string.IsNullOrWhiteSpace(item.Department)
                    ? "Unassigned"
                    : item.Department.Trim();

                int departmentCmriCount = cmriCountsByDepartment.TryGetValue(departmentKey, out int cmriCount)
                    ? cmriCount
                    : 0;

                int combinedDepartmentFailed = item.Failed ;
                int departmentTotalCount = item.HesDownload + combinedDepartmentFailed;

                ws.Cell(brplDeptRow, 2).Value = string.IsNullOrWhiteSpace(item.Department)
                    ? "Unassigned"
                    : item.Department;

                ws.Cell(brplDeptRow, 3).Value = item.HesDownload;
                ws.Cell(brplDeptRow, 4).Value = combinedDepartmentFailed;
                ws.Cell(brplDeptRow, 5).Value = departmentCmriCount;

                // CMRI percentage is measured against the overall meter count.
                ws.Cell(brplDeptRow, 6).Value = totalMeters > 0
                    ? (double)departmentCmriCount / totalMeters
                    : 0;

                ws.Cell(brplDeptRow, 7).Value = departmentTotalCount;

                ws.Cell(brplDeptRow, 8).Value = departmentTotalCount > 0
                    ? (double)item.HesDownload / departmentTotalCount
                    : 0;

                brplDeptRow++;
            }

            // Include CMRI-only departments too, even when they have no HES summary row.
            var existingDepartmentNames = new HashSet<string>(brplDepartment.Select(x => string.IsNullOrWhiteSpace(x.Department) ? "Unassigned" : x.Department.Trim()), StringComparer.OrdinalIgnoreCase);

            foreach (var cmriDepartment in cmriCountsByDepartment.OrderBy(x => x.Key))
            {
                if (existingDepartmentNames.Contains(cmriDepartment.Key))
                {
                    continue;
                }

                ws.Cell(brplDeptRow, 2).Value = cmriDepartment.Key;
                ws.Cell(brplDeptRow, 3).Value = 0;
                ws.Cell(brplDeptRow, 4).Value = cmriDepartment.Value;
                ws.Cell(brplDeptRow, 5).Value = cmriDepartment.Value;
                ws.Cell(brplDeptRow, 6).Value = totalMeters > 0
                    ? (double)cmriDepartment.Value / totalMeters
                    : 0;
                ws.Cell(brplDeptRow, 7).Value = cmriDepartment.Value;
                ws.Cell(brplDeptRow, 8).Value = 0;
                brplDeptRow++;
            }

            int departmentEndRow = brplDeptRow - 1;

            // ============================================================
            // FAILURE DATA
            // ============================================================
            int brplFailureRow = tableHeaderRow + 1;

            int brplFailureTotal =
                brplFailureReasons.Sum(x => x.count ?? 0) + totalCmriRecords;

            foreach (var item in brplFailureReasons.OrderByDescending(x => x.count ?? 0))
            {
                int count = item.count ?? 0;

                // Failure reason spans J:L.
                ws.Range(brplFailureRow, 10, brplFailureRow, 12).Merge();

                ws.Cell(brplFailureRow, 10).Value =
                    string.IsNullOrWhiteSpace(item.FeilureReason)
                        ? "Unknown"
                        : item.FeilureReason;

                ws.Cell(brplFailureRow, 13).Value = count;
                ws.Cell(brplFailureRow, 14).Value = brplFailureTotal > 0
                    ? (double)count / brplFailureTotal
                    : 0;

                brplFailureRow++;
            }

            // CMRI downloads are included in the combined failed total.
            if (totalCmriRecords > 0)
            {
                ws.Range(brplFailureRow, 10, brplFailureRow, 12).Merge();
                ws.Cell(brplFailureRow, 10).Value = "CMRI DOWNLOAD";
                ws.Cell(brplFailureRow, 13).Value = totalCmriRecords;
                ws.Cell(brplFailureRow, 14).Value = brplFailureTotal > 0
                    ? (double)totalCmriRecords / brplFailureTotal
                    : 0;

                brplFailureRow++;
            }

            int failureEndRow = brplFailureRow - 1;

            int analysisEndRow = Math.Max(departmentEndRow, failureEndRow);

            if (departmentEndRow >= tableHeaderRow + 1)
            {
                StyleModernTable(ws, tableHeaderRow, departmentEndRow, 2, 8);

                ws.Range(tableHeaderRow + 1, 6, departmentEndRow, 6)
                    .Style
                    .NumberFormat
                    .Format = "0.0%";

                ws.Range(tableHeaderRow + 1, 8, departmentEndRow, 8)
                    .Style
                    .NumberFormat
                    .Format = "0.0%";

                ws.Range(tableHeaderRow + 1, 3, departmentEndRow, 5)
                    .Style
                    .NumberFormat
                    .Format = "#,##0";

                ws.Range(tableHeaderRow + 1, 7, departmentEndRow, 7)
                    .Style
                    .NumberFormat
                    .Format = "#,##0";
            }

            if (failureEndRow >= tableHeaderRow + 1)
            {
                StyleModernTable(ws, tableHeaderRow, failureEndRow, 10, 14);

                // Restore the merged reason cells after table styling.
                for (int row = tableHeaderRow + 1; row <= failureEndRow; row++)
                {
                    ws.Range(row, 10, row, 12).Merge();

                    ws.Cell(row, 10)
                        .Style
                        .Alignment
                        .Horizontal = XLAlignmentHorizontalValues.Left;

                    ws.Cell(row, 10)
                        .Style
                        .Alignment
                        .Indent = 1;
                }

                ws.Range(tableHeaderRow + 1, 13, failureEndRow, 13)
                    .Style
                    .NumberFormat
                    .Format = "#,##0";

                ws.Range(tableHeaderRow + 1, 14, failureEndRow, 14)
                    .Style
                    .NumberFormat
                    .Format = "0.0%";
            }

            if (analysisEndRow >= tableHeaderRow + 1)
            {
                for (int row = tableHeaderRow + 1; row <= analysisEndRow; row++)
                {
                    if (row % 2 == 0)
                    {
                        ws.Range(row, 2, row, 8)
                            .Style
                            .Fill
                            .BackgroundColor = XLColor.FromHtml("#F8FAFC");

                        ws.Range(row, 10, row, 14)
                            .Style
                            .Fill
                            .BackgroundColor = XLColor.FromHtml("#F8FAFC");
                    }
                }
            }

            // Keep a compact but readable dashboard.
            for (int row = analysisHeaderRow; row <= analysisEndRow; row++)
            {
                if (ws.Row(row).Height < 20)
                {
                    ws.Row(row).Height = 20;
                }
            }

            int footerRow = analysisEndRow + 2;

            ws.Range(footerRow, 2, footerRow, 19).Merge();

            ws.Cell(footerRow, 2).Value = "MANAGEMENT SUMMARY – BRPL  |  " +
                $"{totalDownloaded:#,##0} of {totalMeters:#,##0} meters downloaded ({downloadRate:0.0%})  |  " +
                $"{totalFailed:#,##0} failed (HES failed {failureRate:0.0%})  |  " +
                $"{brplBilledMeter:#,##0} billed ({totalBilledRate:0.0%})  |  " +
                $"{brplBilledPendingCount:#,##0} pending billed ({totalBilledPendingRate:0.0%}).";

            var footer = ws.Range(footerRow, 2, footerRow, 19);

            footer.Style
                .Fill
                .BackgroundColor = Palette.LightGrey;

            footer.Style
                .Font
                .FontColor = Palette.Dark;

            footer.Style
                .Font
                .Bold = true;

            footer.Style
                .Font
                .FontSize = 9.5;

            footer.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            footer.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            footer.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            footer.Style
                .Border
                .OutsideBorderColor = Palette.Border;

            ws.Row(footerRow).Height = 28;

            var usedRange = ws.RangeUsed();

            if (usedRange != null)
            {
                usedRange.Style
                    .Font
                    .FontName = BodyFont;

                usedRange.Style
                    .Alignment
                    .Vertical = XLAlignmentVerticalValues.Center;
            }

            ws.SheetView.FreezeRows(5);
        }





        private void CreateMeterMakeCycleSummarySheet(
            XLWorkbook workbook,
            List<HesDownloadMeter> downloadedData,
            List<MeterDownloadDetailedSummary> failedData,
            List<CMRIDownload> cmriData)
        {
            var ws = workbook.Worksheets.Add("HES Summary");

            ws.TabColor = Palette.Orange;
            ws.ShowGridLines = false;

            // =========================================================
            // 1. HES DOWNLOADED RECORDS
            // =========================================================

            var downloadedRecords = (downloadedData ?? new List<HesDownloadMeter>())
                .Select(x => (
                    Department: string.IsNullOrWhiteSpace(x.SapDepartment)
                        ? "Unassigned"
                        : x.SapDepartment.Trim(),

                    MeterMake: string.IsNullOrWhiteSpace(x.MeterType)
                        ? "Unassigned"
                        : x.MeterType.Trim(),

                    Cycle: string.IsNullOrWhiteSpace(x.Cycle)
                        ? "Unassigned"
                        : x.Cycle.Trim()
                ))
                .ToList();

            // =========================================================
            // 2. HES FAILED RECORDS
            // =========================================================

            var hesFailedRecords = (failedData ?? new List<MeterDownloadDetailedSummary>())
                .Select(x => (
                    Department: string.IsNullOrWhiteSpace(x.SapDepartment)
                        ? "Unassigned"
                        : x.SapDepartment.Trim(),

                    MeterMake: string.IsNullOrWhiteSpace(x.MeterType)
                        ? "Unassigned"
                        : x.MeterType.Trim(),

                    Cycle: string.IsNullOrWhiteSpace(x.Cycle)
                        ? "Unassigned"
                        : x.Cycle.Trim()
                ))
                .ToList();

            // =========================================================
            // 3. CMRI RECORDS
            // =========================================================

            var cmriRecords = (cmriData ?? new List<CMRIDownload>())
                .Select(x => (
                    Department: string.IsNullOrWhiteSpace(x.Department)
                        ? "Unassigned"
                        : x.Department.Trim(),

                    MeterMake: string.IsNullOrWhiteSpace(x.MeterType)
                        ? "Unassigned"
                        : x.MeterType.Trim(),

                    Cycle: string.IsNullOrWhiteSpace(x.Cycle)
                        ? "Unassigned"
                        : x.Cycle.Trim()
                ))
                .ToList();

            // =========================================================
            // 4. COMBINED FAILED RECORDS = HES FAILED + CMRI
            // CMRI will appear in both RED and ORANGE tables.
            // =========================================================

            var failedRecords = hesFailedRecords
                .Concat(cmriRecords)
                .ToList();

            // =========================================================
            // 5. GET ALL DEPARTMENTS
            // =========================================================

            var departments = downloadedRecords
                .Select(x => x.Department)
                .Concat(failedRecords.Select(x => x.Department))
                .Concat(cmriRecords.Select(x => x.Department))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            // =========================================================
            // 6. CALCULATE REQUIRED SHEET WIDTH
            // =========================================================

            int maxLastColumn = 8;

            foreach (var department in departments)
            {
                var departmentDownloaded = downloadedRecords
                    .Where(x => string.Equals(
                        x.Department,
                        department,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var departmentFailed = failedRecords
                    .Where(x => string.Equals(
                        x.Department,
                        department,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var departmentCmri = cmriRecords
                    .Where(x => string.Equals(
                        x.Department,
                        department,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                int downloadCycles = Math.Max(
                    1,
                    departmentDownloaded
                        .Select(x => x.Cycle)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count()
                );

                int failedCycles = Math.Max(
                    1,
                    departmentFailed
                        .Select(x => x.Cycle)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count()
                );

                int cmriCycles = Math.Max(
                    1,
                    departmentCmri
                        .Select(x => x.Cycle)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count()
                );

                // TABLE 1: HES DOWNLOADED
                int downloadLastColumn = 2 + downloadCycles + 2;

                // TABLE 2: HES FAILED + CMRI
                int failedStartColumn = downloadLastColumn + 2;
                int failedLastColumn = failedStartColumn + failedCycles + 2;

                // TABLE 3: CMRI DOWNLOADED
                int cmriStartColumn = failedLastColumn + 2;
                int cmriLastColumn = cmriStartColumn + cmriCycles + 2;

                maxLastColumn = Math.Max(maxLastColumn, cmriLastColumn);
            }

            ws.Column(1).Width = 3;

            // =========================================================
            // 7. MAIN TITLE
            // =========================================================

            ws.Range(2, 2, 3, maxLastColumn).Merge();

            ws.Cell(2, 2).Value =
                "SMART METER READING - HES & CMRI SUMMARY";

            var title = ws.Range(2, 2, 3, maxLastColumn);

            title.Style.Fill.BackgroundColor = Palette.Navy;
            title.Style.Font.FontColor = Palette.White;
            title.Style.Font.Bold = true;
            title.Style.Font.FontSize = 16;

            title.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Left;

            title.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            title.Style.Alignment.Indent = 1;

            ws.Row(2).Height = 25;
            ws.Row(3).Height = 20;

            // =========================================================
            // 8. GENERATED DATE
            // =========================================================

            ws.Range(4, 2, 4, maxLastColumn).Merge();

            ws.Cell(4, 2).Value =
                $"GENERATED: {DateTime.Now:dd MMM yyyy HH:mm}";

            ws.Range(4, 2, 4, maxLastColumn).Style.Font.FontColor =
                Palette.Grey;

            ws.Range(4, 2, 4, maxLastColumn).Style.Font.Italic = true;

            ws.Range(4, 2, 4, maxLastColumn).Style.Font.FontSize = 9;

            // =========================================================
            // 9. DEPARTMENT-WISE THREE TABLE SUMMARY
            // =========================================================

            int currentRow = 6;

            foreach (var department in departments)
            {
                // -----------------------------------------------------
                // HES DOWNLOADED DATA
                // -----------------------------------------------------

                var departmentDownloaded = downloadedRecords
                    .Where(x => string.Equals(
                        x.Department,
                        department,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                // -----------------------------------------------------
                // HES FAILED + CMRI DATA
                // -----------------------------------------------------

                var departmentFailed = failedRecords
                    .Where(x => string.Equals(
                        x.Department,
                        department,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                // -----------------------------------------------------
                // CMRI ONLY DATA
                // -----------------------------------------------------

                var departmentCmri = cmriRecords
                    .Where(x => string.Equals(
                        x.Department,
                        department,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                // -----------------------------------------------------
                // CALCULATE HES DOWNLOADED TABLE POSITION
                // -----------------------------------------------------

                int downloadCycles = Math.Max(
                    1,
                    departmentDownloaded
                        .Select(x => x.Cycle)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count()
                );

                int downloadLastColumn = 2 + downloadCycles + 2;

                // -----------------------------------------------------
                // CALCULATE HES FAILED TABLE POSITION
                // -----------------------------------------------------

                int failedStartColumn = downloadLastColumn + 2;

                int failedCycles = Math.Max(
                    1,
                    departmentFailed
                        .Select(x => x.Cycle)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count()
                );

                int failedLastColumn = failedStartColumn + failedCycles + 2;

                // -----------------------------------------------------
                // CALCULATE CMRI TABLE POSITION
                // -----------------------------------------------------

                int cmriStartColumn = failedLastColumn + 2;

                // -----------------------------------------------------
                // TABLE 1: HES DOWNLOADED
                // -----------------------------------------------------

                int downloadedEndRow = WriteDepartmentWiseCycleTable(
                    ws,
                    currentRow,
                    2,
                    department,
                    "HES DOWNLOADED",
                    departmentDownloaded,
                    Palette.Green,
                    Palette.LightGreen
                );

                // -----------------------------------------------------
                // TABLE 2: HES FAILED + CMRI
                // -----------------------------------------------------

                int failedEndRow = WriteDepartmentWiseCycleTable(
                    ws,
                    currentRow,
                    failedStartColumn,
                    department,
                    "HES FAILED + CMRI",
                    departmentFailed,
                    Palette.Red,
                    Palette.LightRed
                );

                // -----------------------------------------------------
                // TABLE 3: CMRI DOWNLOADED SEPARATELY
                // -----------------------------------------------------

                int cmriEndRow = WriteDepartmentWiseCycleTable(
                    ws,
                    currentRow,
                    cmriStartColumn,
                    department,
                    "CMRI DOWNLOADED",
                    departmentCmri,
                    Palette.Orange,
                    Palette.LightOrange
                );

                // -----------------------------------------------------
                // MOVE TO NEXT DEPARTMENT
                // USE TALLEST TABLE TO AVOID OVERLAPPING
                // -----------------------------------------------------

                currentRow = Math.Max(
                    downloadedEndRow,
                    Math.Max(failedEndRow, cmriEndRow)
                ) + 3;
            }

            // =========================================================
            // 10. FINAL FORMATTING
            // =========================================================

            var usedRange = ws.RangeUsed();

            if (usedRange != null)
            {
                usedRange.Style.Font.FontName = BodyFont;

                usedRange.Style.Alignment.Vertical =
                    XLAlignmentVerticalValues.Center;
            }

            ws.SheetView.FreezeRows(4);
        }





        // =============================================================
        // DEPARTMENT-WISE DOWNLOADED / FAILED TABLE
        // =============================================================

        private static int WriteDepartmentWiseCycleTable(IXLWorksheet ws, int startRow, int firstColumn, string department, string sectionTitle,
            IEnumerable<(string? Department, string? MeterMake, string? Cycle)> sourceData, XLColor accentColor, XLColor lightColor)
        {
            var records = sourceData
                .Select(x => new
                {
                    Department = string.IsNullOrWhiteSpace(x.Department) ? "Unassigned" : x.Department.Trim(),

                    MeterMake = string.IsNullOrWhiteSpace(x.MeterMake) ? "Unassigned" : x.MeterMake.Trim(),

                    Cycle = string.IsNullOrWhiteSpace(x.Cycle) ? "Unassigned" : x.Cycle.Trim()
                })
                .ToList();

            var cycles = records
                .Select(x => x.Cycle)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var meterMakes = records
                .Select(x => x.MeterMake)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int cycleCount = Math.Max(1, cycles.Count);

            int lastColumn = firstColumn + cycleCount + 2;

            int currentRow = startRow;

            // =========================================================
            // PANEL HEADER
            // =========================================================

            var panelHeader = ws.Range(currentRow, firstColumn, currentRow, lastColumn);

            panelHeader.Merge();

            panelHeader.FirstCell().Value = $"{department.ToUpperInvariant()} - {sectionTitle}";

            panelHeader.Style.Fill.BackgroundColor = accentColor;
            panelHeader.Style.Font.FontColor = Palette.White;
            panelHeader.Style.Font.Bold = true;
            panelHeader.Style.Font.FontSize = 10;

            panelHeader.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

            panelHeader.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            panelHeader.Style.Alignment.Indent = 1;

            panelHeader.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

            panelHeader.Style.Border.OutsideBorderColor = accentColor;

            ws.Row(currentRow).Height = 24;

            currentRow++;

            // =========================================================
            // TABLE HEADER
            // =========================================================

            ws.Cell(currentRow, firstColumn).Value = "Department";

            ws.Cell(currentRow, firstColumn + 1).Value = "Meter Make";

            for (int i = 0; i < cycles.Count; i++)
            {
                ws.Cell(currentRow, firstColumn + 2 + i).Value = cycles[i];
            }

            ws.Cell(currentRow, lastColumn).Value = "Grand Total";

            var header = ws.Range(currentRow, firstColumn, currentRow, lastColumn);

            header.Style.Fill.BackgroundColor = accentColor;
            header.Style.Font.FontColor = Palette.White;
            header.Style.Font.Bold = true;
            header.Style.Font.FontSize = 9;

            header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            header.Style.Alignment.WrapText = true;

            header.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

            header.Style.Border.InsideBorder = XLBorderStyleValues.Hair;

            ws.Row(currentRow).Height = 27;

            currentRow++;

            int dataStartRow = currentRow;

            // =========================================================
            // NO DATA
            // =========================================================

            if (meterMakes.Count == 0)
            {
                var noData = ws.Range(currentRow, firstColumn, currentRow, lastColumn);

                noData.Merge();

                noData.FirstCell().Value = "No data available";

                noData.Style.Font.FontColor = Palette.Grey;
                noData.Style.Font.Italic = true;

                noData.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                noData.Style.Fill.BackgroundColor = Palette.LightGrey;

                noData.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

                ws.Row(currentRow).Height = 22;

                return currentRow + 1;
            }

            // =========================================================
            // METER MAKE ROWS
            // =========================================================

            foreach (var meterMake in meterMakes)
            {
                ws.Cell(currentRow, firstColumn).Value = department;

                ws.Cell(currentRow, firstColumn + 1).Value =
                    meterMake;

                int meterMakeTotal = 0;

                for (int i = 0; i < cycles.Count; i++)
                {
                    string cycle = cycles[i];

                    int count = records.Count(x => string.Equals(x.MeterMake, meterMake, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Cycle, cycle, StringComparison.OrdinalIgnoreCase));

                    ws.Cell(currentRow, firstColumn + 2 + i).Value = count;

                    meterMakeTotal += count;
                }

                ws.Cell(currentRow, lastColumn).Value = meterMakeTotal;

                currentRow++;
            }

            // =========================================================
            // DEPARTMENT TOTAL
            // =========================================================

            int totalRow = currentRow;

            ws.Cell(totalRow, firstColumn).Value = department.ToUpperInvariant() + " TOTAL";

            int departmentGrandTotal = 0;

            for (int i = 0; i < cycles.Count; i++)
            {
                string cycle = cycles[i];

                int cycleTotal = records.Count(x => string.Equals(x.Cycle, cycle, StringComparison.OrdinalIgnoreCase));

                ws.Cell(totalRow, firstColumn + 2 + i).Value = cycleTotal;

                departmentGrandTotal += cycleTotal;
            }

            ws.Cell(totalRow, lastColumn).Value = departmentGrandTotal;

            // =========================================================
            // TOTAL ROW STYLE
            // =========================================================

            var totalRange = ws.Range(totalRow, firstColumn, totalRow, lastColumn);

            totalRange.Style.Fill.BackgroundColor = lightColor;
            totalRange.Style.Font.FontColor = accentColor;
            totalRange.Style.Font.Bold = true;

            totalRange.Style.Border.TopBorder = XLBorderStyleValues.Thin;

            totalRange.Style.Border.TopBorderColor = accentColor;

            // =========================================================
            // TABLE STYLE
            // =========================================================

            var dataRange = ws.Range(dataStartRow, firstColumn, totalRow, lastColumn);

            dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Hair;

            dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

            dataRange.Style.Border.OutsideBorderColor = Palette.Border;

            dataRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            for (int row = dataStartRow; row < totalRow; row++)
            {
                if ((row - dataStartRow) % 2 == 1)
                {
                    ws.Range(row, firstColumn, row, lastColumn).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
                }
            }

            // =========================================================
            // NUMBER FORMATTING
            // =========================================================

            ws.Range(dataStartRow, firstColumn + 2, totalRow, lastColumn).Style.NumberFormat.Format = "#,##0";

            ws.Range(dataStartRow, firstColumn + 2, totalRow, lastColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            // =========================================================
            // COLUMN WIDTHS
            // =========================================================

            ws.Column(firstColumn).Width = 19;
            ws.Column(firstColumn + 1).Width = 17;

            for (int i = 0; i < cycles.Count; i++)
            {
                ws.Column(firstColumn + 2 + i).Width = 11;
            }

            ws.Column(lastColumn).Width = 15;

            return totalRow + 1;
        }



        // =============================================================
        // DEPARTMENT-WISE CYCLE SUMMARY
        // Creates a separate table for every department.
        // =============================================================
        private static int WriteDepartmentWiseCycleSummary(IXLWorksheet ws, int startRow, string sectionTitle, IEnumerable<(string? Department, string? MeterMake, string? Cycle)> sourceData,
            int firstColumn, XLColor accentColor, XLColor lightColor)
        {
            // =========================================================
            // NORMALIZE RECORDS
            // =========================================================

            var records = sourceData
                .Select(x => new
                {
                    Department = string.IsNullOrWhiteSpace(x.Department)
                        ? "Unassigned"
                        : x.Department.Trim(),

                    MeterMake = string.IsNullOrWhiteSpace(x.MeterMake)
                        ? "Unassigned"
                        : x.MeterMake.Trim(),

                    Cycle = string.IsNullOrWhiteSpace(x.Cycle)
                        ? "Unassigned"
                        : x.Cycle.Trim()
                })
                .ToList();

            // =========================================================
            // CALCULATE PANEL WIDTH
            // =========================================================

            int maxCycles = records
                .GroupBy(x => x.Department, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Select(x => x.Cycle)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count())
                .DefaultIfEmpty(1)
                .Max();

            maxCycles = Math.Max(1, maxCycles);

            int panelLastColumn = firstColumn + maxCycles + 2;

            int currentRow = startRow;

            // =========================================================
            // SECTION TITLE
            // =========================================================

            var sectionRange = ws.Range(currentRow, firstColumn, currentRow, panelLastColumn);

            sectionRange.Merge();

            sectionRange.FirstCell().Value = sectionTitle;

            sectionRange.Style.Fill.BackgroundColor = accentColor;
            sectionRange.Style.Font.FontColor = Palette.White;
            sectionRange.Style.Font.Bold = true;
            sectionRange.Style.Font.FontSize = 11;

            sectionRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

            sectionRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            sectionRange.Style.Alignment.Indent = 1;

            sectionRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

            ws.Row(currentRow).Height = 25;

            currentRow += 2;

            // =========================================================
            // DEPARTMENTS
            // =========================================================

            var departments = records
                .Select(x => x.Department)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (departments.Count == 0)
            {
                ws.Cell(currentRow, firstColumn).Value = "No data available";

                ws.Cell(currentRow, firstColumn).Style.Font.FontColor = Palette.Grey;

                return currentRow + 2;
            }

            // =========================================================
            // DEPARTMENT-WISE TABLES
            // =========================================================

            foreach (var department in departments)
            {
                var departmentRecords = records
                    .Where(x => string.Equals(x.Department, department, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var cycles = departmentRecords
                    .Select(x => x.Cycle)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var meterMakes = departmentRecords
                    .Select(x => x.MeterMake)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                int lastColumn = firstColumn + cycles.Count + 2;

                int grandTotalColumn = lastColumn;

                // =====================================================
                // TABLE HEADER
                // =====================================================

                ws.Cell(currentRow, firstColumn).Value = "Department";

                ws.Cell(currentRow, firstColumn + 1).Value = "Meter Make";

                for (int i = 0; i < cycles.Count; i++)
                {
                    ws.Cell(currentRow, firstColumn + 2 + i).Value = cycles[i];
                }

                ws.Cell(currentRow, grandTotalColumn).Value = "Grand Total";

                var header = ws.Range(currentRow, firstColumn, currentRow, lastColumn);

                header.Style.Fill.BackgroundColor = accentColor;
                header.Style.Font.FontColor = Palette.White;
                header.Style.Font.Bold = true;
                header.Style.Font.FontSize = 9;

                header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

                header.Style.Alignment.WrapText = true;

                header.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

                header.Style.Border.InsideBorder = XLBorderStyleValues.Hair;

                ws.Row(currentRow).Height = 28;

                currentRow++;

                int departmentStartRow = currentRow;

                // =====================================================
                // METER MAKE ROWS
                // =====================================================

                foreach (var meterMake in meterMakes)
                {
                    ws.Cell(currentRow, firstColumn).Value = department;

                    ws.Cell(currentRow, firstColumn + 1).Value = meterMake;

                    int meterMakeTotal = 0;

                    for (int i = 0; i < cycles.Count; i++)
                    {
                        string cycle = cycles[i];

                        int count = departmentRecords.Count(x => string.Equals(x.MeterMake, meterMake, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Cycle, cycle, StringComparison.OrdinalIgnoreCase));

                        ws.Cell(currentRow, firstColumn + 2 + i).Value = count;

                        meterMakeTotal += count;
                    }

                    ws.Cell(currentRow, grandTotalColumn).Value = meterMakeTotal;

                    currentRow++;
                }

                // =====================================================
                // DEPARTMENT TOTAL
                // =====================================================

                int totalRow = currentRow;

                ws.Cell(totalRow, firstColumn).Value = department.ToUpperInvariant() + " TOTAL";

                ws.Cell(totalRow, firstColumn + 1).Value = "";

                int departmentGrandTotal = 0;

                for (int i = 0; i < cycles.Count; i++)
                {
                    string cycle = cycles[i];

                    int cycleTotal = departmentRecords.Count(x => string.Equals(x.Cycle, cycle, StringComparison.OrdinalIgnoreCase));

                    ws.Cell(totalRow, firstColumn + 2 + i).Value = cycleTotal;

                    departmentGrandTotal += cycleTotal;
                }

                ws.Cell(totalRow, grandTotalColumn).Value = departmentGrandTotal;

                var totalRange = ws.Range(totalRow, firstColumn, totalRow, lastColumn);

                totalRange.Style.Fill.BackgroundColor = lightColor;
                totalRange.Style.Font.Bold = true;
                totalRange.Style.Font.FontColor = accentColor;

                totalRange.Style.Border.TopBorder = XLBorderStyleValues.Thin;

                totalRange.Style.Border.TopBorderColor = accentColor;

                // =====================================================
                // TABLE FORMATTING
                // =====================================================

                var dataRange = ws.Range(departmentStartRow, firstColumn, totalRow, lastColumn);

                dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Hair;

                dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

                dataRange.Style.Border.OutsideBorderColor = Palette.Border;

                dataRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

                // Alternate row colors.
                for (int row = departmentStartRow; row < totalRow; row++)
                {
                    if ((row - departmentStartRow) % 2 == 1)
                    {
                        ws.Range(row, firstColumn, row, lastColumn).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
                    }
                }

                // Numeric columns.
                ws.Range(departmentStartRow, firstColumn + 2, totalRow, lastColumn).Style.NumberFormat.Format = "#,##0";

                ws.Range(departmentStartRow, firstColumn + 2, totalRow, lastColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // Column widths.
                ws.Column(firstColumn).Width = 20;

                ws.Column(firstColumn + 1).Width = 20;

                for (int i = 0; i < cycles.Count; i++)
                {
                    ws.Column(firstColumn + 2 + i).Width = 12;
                }

                ws.Column(grandTotalColumn).Width = 16;

                currentRow += 3;
            }

            return currentRow;
        }

        // ============================================================
        // PANEL HEADER
        // ============================================================
        private static void WriteDashboardPanelHeader(IXLWorksheet ws, int row, int firstColumn, int lastColumn, string title, XLColor background, XLColor fontColor)
        {
            var range = ws.Range(row, firstColumn, row, lastColumn);

            range.Merge();

            range.FirstCell().Value = title;

            range.Style
                .Fill
                .BackgroundColor = background;

            range.Style
                .Font
                .FontColor = fontColor;

            range.Style
                .Font
                .Bold = true;

            range.Style
                .Font
                .FontSize = 10;

            range.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Left;

            range.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            range.Style
                .Alignment
                .Indent = 1;

            range.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            range.Style
                .Border
                .OutsideBorderColor = background;

            ws.Row(row).Height = 20;
        }

        // ============================================================
        // COMPANY SUMMARY LABEL
        // ============================================================

        private static string CompanySummaryLabel(bool isSuperAdmin, string company)
        {
            return "MANAGEMENT SUMMARY – BRPL";
        }

        // ============================================================
        // DASHBOARD BANNER
        // ============================================================

        private static void WriteDashboardBanner(IXLWorksheet ws, int row, string title, XLColor background, XLColor fontColor)
        {
            var range = ws.Range(row, 2, row, 12);

            range.Merge();

            range.FirstCell().Value = title;

            range.Style
                .Fill
                .BackgroundColor = background;

            range.Style
                .Font
                .FontColor = fontColor;

            range.Style
                .Font
                .Bold = true;

            range.Style
                .Font
                .FontSize = 10.5;

            range.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Left;

            range.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            range.Style
                .Alignment
                .Indent = 1;

            ws.Row(row).Height = 20;
        }


        // ============================================================
        // KPI CARD
        // ============================================================

        private static void CreateModernKpiCard(IXLWorksheet ws, int row, int firstColumn, int lastColumn, string label, string value, XLColor accent)
        {
            var card = ws.Range(row, firstColumn, row + 2, lastColumn);

            card.Style
                .Fill
                .BackgroundColor = Palette.White;

            card.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            card.Style
                .Border
                .OutsideBorderColor = Palette.Border;


            var accentRange = ws.Range(row, firstColumn, row, lastColumn);

            accentRange.Style
                .Fill
                .BackgroundColor = accent;


            var labelRange = ws.Range(row + 1, firstColumn, row + 1, lastColumn);

            labelRange.Merge();

            labelRange.FirstCell().Value = label;

            labelRange.Style
                .Font
                .FontColor = Palette.Grey;

            labelRange.Style
                .Font
                .Bold = true;

            labelRange.Style
                .Font
                .FontSize = 8.5;

            labelRange.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            labelRange.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;


            var valueRange = ws.Range(row + 2, firstColumn, row + 2, lastColumn);

            valueRange.Merge();

            valueRange.FirstCell().Value = value;

            valueRange.Style
                .Font
                .FontColor = accent;

            valueRange.Style
                .Font
                .Bold = true;

            valueRange.Style
                .Font
                .FontSize = 19;

            valueRange.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            valueRange.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;


            ws.Row(row).Height = 5;
            ws.Row(row + 1).Height = 17;
            ws.Row(row + 2).Height = 29;
        }


        // ============================================================
        // COMPANY PANEL
        // ============================================================

        private static void WriteCompanyPanel(IXLWorksheet ws, int row, int firstColumn, int lastColumn, string company, int total, int downloaded, int failed, XLColor accent, XLColor background)
        {
            var title = ws.Range(row, firstColumn, row, lastColumn);

            title.Merge();

            title.FirstCell().Value = company;

            title.Style
                .Fill
                .BackgroundColor = accent;

            title.Style
                .Font
                .FontColor = Palette.White;

            title.Style
                .Font
                .Bold = true;

            title.Style
                .Font
                .FontSize = 12;

            title.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Left;

            title.Style
                .Alignment
                .Indent = 1;


            string[] headers =
            {
                "TOTAL",
                "DOWNLOADED",
                "FAILED",
                "DOWNLOAD RATE",
                "FAILURE RATE"
            };


            for (int i = 0; i < headers.Length; i++)
            {
                ws.Cell(row + 1, firstColumn + i).Value = headers[i];
            }

            var headerRange = ws.Range(row + 1, firstColumn, row + 1, lastColumn);

            headerRange.Style
                .Fill
                .BackgroundColor = background;

            headerRange.Style
                .Font
                .Bold = true;

            headerRange.Style
                .Font
                .FontSize = 8;

            headerRange.Style
                .Font
                .FontColor = Palette.Dark;

            headerRange.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            headerRange.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            headerRange.Style
                .Alignment
                .WrapText = true;

            var valueRange = ws.Range(row + 2, firstColumn, row + 2, lastColumn);


            ws.Cell(row + 2, firstColumn)
                .Value = total;

            ws.Cell(row + 2, firstColumn + 1)
                .Value = downloaded;

            ws.Cell(row + 2, firstColumn + 2)
                .Value = failed;


            double downloadRate = total > 0
                    ? (double)downloaded / total
                    : 0;

            double failureRate = total > 0
                    ? (double)failed / total
                    : 0;


            ws.Cell(row + 2, firstColumn + 3)
                .Value = downloadRate;

            ws.Cell(row + 2, firstColumn + 4)
                .Value = failureRate;


            valueRange.Style
                .Fill
                .BackgroundColor = Palette.White;

            valueRange.Style
                .Font
                .Bold = true;

            valueRange.Style
                .Font
                .FontSize = 12;

            valueRange.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            valueRange.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            valueRange.Style
                .Border
                .OutsideBorderColor = Palette.Border;

            valueRange.Style
                .NumberFormat
                .Format = "#,##0";

            var percentageRange = ws.Range(row + 2, firstColumn + 3, row + 2, firstColumn + 4);

            percentageRange.Style
                .Fill
                .BackgroundColor = Palette.White;

            percentageRange.Style
                .Font
                .FontColor = Palette.Dark;

            percentageRange.Style
                .Font
                .Bold = true;

            percentageRange.Style
                .NumberFormat
                .Format = "0.0%";

            percentageRange.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            percentageRange.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;


            var summary =
                ws.Range(row + 3, firstColumn, row + 3, lastColumn);

            summary.Merge();

            summary.FirstCell().Value = $"{downloaded:#,##0} downloaded  •  " + $"{failed:#,##0} failed  •  " + $"Download {downloadRate:0.0%}  •  " + $"Failure {failureRate:0.0%}";


            summary.Style
                .Font
                .FontSize = 8.5;

            summary.Style
                .Font
                .FontColor = Palette.Grey;

            summary.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            summary.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            summary.Style
                .Fill
                .BackgroundColor = background;


            ws.Row(row).Height = 20;
            ws.Row(row + 1).Height = 26;
            ws.Row(row + 2).Height = 27;
            ws.Row(row + 3).Height = 18;
        }


        // ============================================================
        // COMPACT HEADER
        // ============================================================

        private static void SetCompactHeader(IXLWorksheet ws, int row, int firstColumn, string[] headers)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                ws.Cell(row, firstColumn + i)
                    .Value = headers[i];
            }


            var range = ws.Range(row, firstColumn, row, firstColumn + headers.Length - 1);


            range.Style
                .Fill
                .BackgroundColor = XLColor.FromHtml("#E8EEF5");

            range.Style
                .Font
                .Bold = true;

            range.Style
                .Font
                .FontSize = 8.5;

            range.Style
                .Font
                .FontColor = Palette.Dark;

            range.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            range.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            range.Style
                .Alignment
                .WrapText = true;

            range.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            range.Style
                .Border
                .InsideBorder = XLBorderStyleValues.Hair;

            range.Style
                .Border
                .OutsideBorderColor = Palette.Border;

            range.Style
                .Border
                .InsideBorderColor = XLColor.FromHtml("#E2E8F0");


            ws.Row(row).Height = 28;
        }


        // ============================================================
        // MODERN TABLE
        // ============================================================

        private static void StyleModernTable(IXLWorksheet ws, int headerRow, int lastRow, int firstColumn, int lastColumn)
        {
            if (lastRow < headerRow + 1)
            {
                return;
            }


            var range = ws.Range(headerRow + 1, firstColumn, lastRow, lastColumn);

            range.Style
                .Font
                .FontSize = 8.5;

            range.Style
                .Border
                .InsideBorder = XLBorderStyleValues.Hair;

            range.Style
                .Border
                .InsideBorderColor = XLColor.FromHtml("#E2E8F0");

            range.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            range.Style
                .Border
                .OutsideBorderColor = Palette.Border;

            range.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            range.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            var firstColRange = ws.Range(headerRow + 1, firstColumn, lastRow, firstColumn);

            firstColRange.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Left;

            firstColRange.Style
                .Alignment
                .Indent = 1;


            for (int row = headerRow + 1; row <= lastRow; row++)
            {
                if ((row - headerRow) % 2 == 0)
                {
                    ws.Range(row, firstColumn, row, lastColumn)
                        .Style
                        .Fill
                        .BackgroundColor = XLColor.FromHtml("#F8FAFC");
                }
            }
        }


        // ============================================================
        // BRPL DOWNLOADED
        // ============================================================

        private static void CreateBrplDownloadedSheet(XLWorkbook workbook, List<HesDownloadMeter> data)
        {
            var ws = workbook.Worksheets.Add("HES Downloaded");
            ws.TabColor = Palette.Green;
            string[] headers =
            {
                "S.No.",
                "Cons Ref",
                "Meter Number",
                "KWH",
                "KVAH",
                "Reading Date",
                "Phase",
                "Department",
                "Cycle",
                "Division",
                "Seq No",
                "Meter Type",
                "Address"
            };
            SetHeaderRow(ws, 1, headers);

            int row = 2;
            int serial = 1;

            foreach (var item in data)
            {
                ws.Cell(row, 1).Value = serial++;

                ws.Cell(row, 2).Value = item.ConsRef;

                ws.Cell(row, 3).Value = item.MeterNumber;

                ws.Cell(row, 4).Value = item.Kwh;

                ws.Cell(row, 5).Value = item.Kvah;

                ws.Cell(row, 6).Value = item.ReadingDate.HasValue
                    ? item.ReadingDate.Value.ToString("dd-MM-yyyy")
                    : string.Empty;

                ws.Cell(row, 7).Value = item.Phase;

                ws.Cell(row, 8).Value = item.SapDepartment;

                ws.Cell(row, 9).Value = item.Cycle;

                ws.Cell(row, 10).Value = item.SapDivision;

                ws.Cell(row, 11).Value = item.SapSeqNo;

                ws.Cell(row, 12).Value = item.MeterType;

                ws.Cell(row, 13).Value = item.Address;

                row++;
            }

            FormatDataSheet(ws, headers.Length, "BRPL_Downloaded");
        }

        // ============================================================
        // CMRI DOWNLOAD DETAILS
        // ============================================================
        private static void CreateCmriDownloadSheet(XLWorkbook workbook, List<CMRIDownload> data)
        {
            var ws = workbook.Worksheets.Add("CMRI Download");
            ws.TabColor = Palette.Orange;

            string[] headers =
            {
                "S.No.",
                "Cons Ref",
                "Meter Number",
                "KWH",
                "KVAH",
                "Reading Date",
                "Phase",
                "Department",
                "Cycle",
                "Division",
                "Seq No",
                "Meter Type",
                "Address"
            };

            SetHeaderRow(ws, 1, headers);

            int row = 2;
            int serial = 1;

            foreach (var item in data ?? new List<CMRIDownload>())
            {
                ws.Cell(row, 1).Value = serial++;

                ws.Cell(row, 2).Value = item.cons_ref;

                ws.Cell(row, 3).Value = item.meterno;

                ws.Cell(row, 4).Value = item.KWH;

                ws.Cell(row, 5).Value = item.KVAH;

                ws.Cell(row, 6).Value = item.ReadingDate.HasValue
                    ? item.ReadingDate.Value.ToString("dd-MM-yyyy")
                    : string.Empty;

                ws.Cell(row, 7).Value = item.Phase;

                ws.Cell(row, 8).Value = item.Department;

                ws.Cell(row, 9).Value = item.Cycle;

                ws.Cell(row, 10).Value = item.Division;

                ws.Cell(row, 11).Value = item.SapSeqNo;

                ws.Cell(row, 12).Value = item.MeterType;

                ws.Cell(row, 13).Value = item.Address;
                row++;
            }

            FormatDataSheet(ws, headers.Length, "CMRI_Download");

            // Keep identifiers readable and prevent Excel from interpreting them as numbers.
            if (row > 2)
            {
                ws.Range(2, 2, row - 1, 3).Style.NumberFormat.Format = "@";
                ws.Range(2, 7, row - 1, 7).Style.NumberFormat.Format = "@";
                ws.Range(2, 8, row - 1, 8).Style.Alignment.WrapText = true;
            }
        }


        // ============================================================
        // BILLED DATA DETAILS
        // Uses BilledMeterReport records from GetBilledMeterReport().
        // ============================================================

        private static void CreateBilledDataSheet(XLWorkbook workbook, List<BilledMeterReport> data)

        {
            var ws = workbook.Worksheets.Add("Billed Data");

            ws.TabColor = Palette.Green;

            string[] headers =
            {
                "S.No.",
                "Cons Ref",
                "Meter Number",
                "Meter Make",
                "Department",
                "Division",
                "Cycle",
                "Invoice No",
                "Bill Doc No",
                "Billed Unit",
                "Consumer Name",
                "Address",
                "Current Demand"
            };

            SetHeaderRow(ws, 1, headers);

            int row = 2;
            int serial = 1;

            foreach (var item in data ?? new List<BilledMeterReport>())
            {
                ws.Cell(row, 1).Value = serial++;

                ws.Cell(row, 2).Value = item.ConsRef;
                ws.Cell(row, 3).Value = item.MeterNo;
                ws.Cell(row, 4).Value = item.MeterMake;
                ws.Cell(row, 5).Value = item.Department;
                ws.Cell(row, 6).Value = item.Division;
                ws.Cell(row, 7).Value = item.Cycle;
                ws.Cell(row, 8).Value = item.InvoiceNo;
                ws.Cell(row, 9).Value = item.BillDocNo;
                ws.Cell(row, 10).Value = item.BilledUnit;
                ws.Cell(row, 11).Value = item.Name;
                ws.Cell(row, 12).Value = item.Address;
                ws.Cell(row, 13).Value = item.CurrentDemand;

                row++;
            }

            FormatDataSheet(
                ws,
                headers.Length,
                "Billed_Data");

            if (row > 2)
            {
                // Keep identifiers as text.
                ws.Range(2, 2, row - 1, 3)
                    .Style.NumberFormat.Format = "@";

                ws.Range(2, 8, row - 1, 9)
                    .Style.NumberFormat.Format = "@";

                // Readable address and consumer name.
                ws.Range(2, 11, row - 1, 12)
                    .Style.Alignment.WrapText = true;

                ws.Range(2, 13, row - 1, 13)
                    .Style.NumberFormat.Format = "#,##0.00";
            }
        }


        // BRPL FAILED

        private static void CreateBrplFailedSheet(XLWorkbook workbook, List<MeterDownloadDetailedSummary> data)
        {
            var ws = workbook.Worksheets.Add("HES Failed");

            ws.TabColor = Palette.Red;

            // COLUMN ORDER
            string[] headers =
            {
                "S.No.",
                "Cons Ref",
                "Meter Number",
                "Phase",
                "Department",
                "Division",
                "Seq No",
                "Meter Type",
                "Download Failed Since",
                "Download Failed Days",
                "Failure Reason",
                "Scheduler Message",
                "Entry Date",
                "Address"
            };

            SetHeaderRow(ws, 1, headers);
            int row = 2;
            int serial = 1;

            foreach (var item in data)
            {

                // S.NO.
                ws.Cell(row, 1).Value = serial++;

                // METER NUMBER
                ws.Cell(row, 3).Value = item.MeterNumber;

                // CONS REF
                ws.Cell(row, 2).Value = item.ConsRef;

                // PHASE
                ws.Cell(row, 4).Value = item.Phase;

                // DEPARTMENT
                ws.Cell(row, 5).Value = item.SapDepartment;

                // DIVISION
                ws.Cell(row, 6).Value = item.SapDivision;

                // SEQ NO
                ws.Cell(row, 7).Value = item.SapSeqNo;

                // METER TYPE
                ws.Cell(row, 8).Value = item.MeterType;

                // DOWNLOAD FAILED SINCE
                if (item.DownloadFailedSince.HasValue)
                {
                    ws.Cell(row, 9).Value = item.DownloadFailedSince.Value;

                    ws.Cell(row, 9).Style
                        .DateFormat
                        .Format = "dd-MM-yyyy";
                }

                // DOWNLOAD FAILED DAYS
                ws.Cell(row, 10).Value = item.DownloadFailedDays;

                // RED IF FAILED DAYS >= 5
                if (item.DownloadFailedDays >= 5)
                {
                    ws.Cell(row, 10)
                        .Style
                        .Fill
                        .SetBackgroundColor(XLColor.Red);

                    ws.Cell(row, 10)
                        .Style
                        .Font
                        .SetBold();

                    ws.Cell(row, 10)
                        .Style
                        .Font
                        .SetFontColor(XLColor.White);

                    ws.Cell(row, 10)
                        .Style
                        .Alignment
                        .Horizontal = XLAlignmentHorizontalValues.Center;

                    ws.Cell(row, 10)
                        .Style
                        .Alignment
                        .Vertical = XLAlignmentVerticalValues.Center;
                }


                // FAILURE REASON
                ws.Cell(row, 11).Value = GetBrplFailureReason(item.SchedulerMessage);


                // SCHEDULER MESSAGE
                ws.Cell(row, 12).Value = item.SchedulerMessage;



                // ENTRY DATE
                if (item.EntryDate.HasValue)
                {
                    ws.Cell(row, 13).Value = item.EntryDate.Value;

                    ws.Cell(row, 13)
                        .Style
                        .DateFormat
                        .Format = "dd-MM-yyyy HH:mm:ss";
                }

                // ADDRESS
                ws.Cell(row, 14).Value = item.Address;
                row++;
            }


            // FORMAT SHEET
            FormatDataSheet(ws, headers.Length, "BRPL_Failed");
        }


        // ============================================================
        // BYPL DOWNLOADED
        // ============================================================

        /*
        private static void CreateByplDownloadedSheet(
            XLWorkbook workbook,
            List<HesDownloadMeterBypl> data)
        {
            var ws =
                workbook.Worksheets.Add(
                    "BYPL Downloaded");

            ws.TabColor =
                Palette.Green;


            string[] headers =
            {
        "S.No.",
        "Meter Number",
        "Cons Ref",
        "Phase",
        "Department",
        "Division",
        "Seq No",
        "Address",
        "Meter Type"
    };


            SetHeaderRow(
                ws,
                1,
                headers);


            int row = 2;
            int serial = 1;


            foreach (var item in data)
            {
                ws.Cell(row, 1).Value =
                    serial++;

                ws.Cell(row, 2).Value =
                    item.MeterNumber;

                ws.Cell(row, 3).Value =
                    item.ConsRef;

                ws.Cell(row, 4).Value =
                    item.Phase;

                ws.Cell(row, 5).Value =
                    item.SapDepartment;

                ws.Cell(row, 6).Value =
                    item.SapDivision;

                ws.Cell(row, 7).Value =
                    item.SapSeqNo;

                ws.Cell(row, 8).Value =
                    item.Address;

                ws.Cell(row, 9).Value =
                    item.MeterType;

                row++;
            }


            FormatDataSheet(
                ws,
                headers.Length,
                "BYPL_Downloaded");
        }


        */

        // ============================================================
        // BYPL FAILED
        // ============================================================

        /*
        private static void CreateByplFailedSheet(
            XLWorkbook workbook,
            List<MeterDownloadDetailedSummaryBypl> data)
        {
            var ws =
                workbook.Worksheets.Add(
                    "BYPL Failed");

            ws.TabColor =
                Palette.Red;


            string[] headers =
            {
        "S.No.",
        "Meter Number",
        "Cons Ref",
        "Phase",
        "Department",
        "Division",
        "Seq No",
        "Address",
        "Meter Type",
        "Failure Reason",
        "Entry Date",
        "Download Failed Since",
        "Download Failed Days"
    };


            SetHeaderRow(
                ws,
                1,
                headers);


            int row = 2;
            int serial = 1;


            foreach (var item in data)
            {
                ws.Cell(row, 1).Value =
                    serial++;

                ws.Cell(row, 2).Value =
                    item.MeterNumber;

                ws.Cell(row, 3).Value =
                    item.ConsRef;

                ws.Cell(row, 4).Value =
                    item.Phase;

                ws.Cell(row, 5).Value =
                    item.SapDepartment;

                ws.Cell(row, 6).Value =
                    item.SapDivision;

                ws.Cell(row, 7).Value =
                    item.SapSeqNo;

                ws.Cell(row, 8).Value =
                    item.Address;

                ws.Cell(row, 9).Value =
                    item.MeterType;

                ws.Cell(row, 10).Value =
                    item.SchedulerMessage;


                // ========================================================
                // ENTRY DATE
                // ========================================================

                if (item.EntryDate.HasValue)
                {
                    ws.Cell(row, 11).Value =
                        item.EntryDate.Value;

                    ws.Cell(row, 11)
                        .Style
                        .DateFormat
                        .Format =
                        "dd-MM-yyyy HH:mm:ss";
                }


                // ========================================================
                // DOWNLOAD FAILED SINCE
                // ========================================================

                if (item.DownloadFailedSince.HasValue)
                {
                    ws.Cell(row, 12).Value =
                        item.DownloadFailedSince.Value;

                    ws.Cell(row, 12)
                        .Style
                        .DateFormat
                        .Format =
                        "dd-MM-yyyy";
                }


                // ========================================================
                // DOWNLOAD FAILED DAYS
                // ========================================================

                ws.Cell(row, 13).Value =
                    item.DownloadFailedDays;


                // ========================================================
                // RED IF FAILED DAYS >= 5
                // ========================================================

                if (item.DownloadFailedDays >= 5)
                {
                    ws.Cell(row, 13)
                        .Style
                        .Fill
                        .SetBackgroundColor(
                            XLColor.Red);

                    ws.Cell(row, 13)
                        .Style
                        .Font
                        .SetBold();

                    ws.Cell(row, 13)
                        .Style
                        .Font
                        .SetFontColor(
                            XLColor.White);

                    ws.Cell(row, 13)
                        .Style
                        .Alignment
                        .Horizontal =
                        XLAlignmentHorizontalValues.Center;

                    ws.Cell(row, 13)
                        .Style
                        .Alignment
                        .Vertical =
                        XLAlignmentVerticalValues.Center;
                }


                row++;
            }


            FormatDataSheet(
                ws,
                headers.Length,
                "BYPL_Failed");
        }


        */

        // ============================================================
        // BRPL FAILURE REASON
        // ============================================================

        private static string GetBrplFailureReason(string? message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return "Others Failure Reason";
            }

            var value = message.ToUpperInvariant();


            if (value.Contains("SYSTEM TITLE"))
            {
                return "System Title Mismatch";
            }


            if (value.Contains("TCP"))
            {
                return "TCP Connection Failed";
            }


            if (value.Contains("NO DATA"))
            {
                return "No Data Found";
            }


            return "Others Failure Reason";
        }


        // ============================================================
        // DETAIL HEADER
        // ============================================================

        private static void SetHeaderRow(IXLWorksheet ws, int row, string[] headers)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                ws.Cell(row, i + 1)
                    .Value = headers[i];
            }

            var range = ws.Range(row, 1, row, headers.Length);

            range.Style
                .Font
                .Bold = true;

            range.Style
                .Font
                .FontColor = Palette.White;

            range.Style
                .Font
                .FontSize = 10.5;

            range.Style
                .Fill
                .BackgroundColor = Palette.Navy;

            range.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Center;

            range.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            range.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            range.Style
                .Border
                .InsideBorder = XLBorderStyleValues.Thin;

            range.Style
                .Border
                .OutsideBorderColor = Palette.Navy;

            range.Style
                .Border
                .InsideBorderColor = XLColor.FromHtml("#335F91");

            ws.SheetView.FreezeRows(row);
            ws.Row(row).Height =
                22;
        }


        private static void CreateCmriSummarySheet(XLWorkbook workbook, List<CMRIDownload> cmriData)
        {
            var ws = workbook.Worksheets.Add("CMRI Summary");

            ws.TabColor = Palette.Orange;
            ws.ShowGridLines = false;

            // =========================================================
            // NORMALIZE CMRI RECORDS
            // =========================================================

            var cmriRecords = (cmriData ?? new List<CMRIDownload>())
                .Select(x => (
                    Department: string.IsNullOrWhiteSpace(x.Department)
                        ? "Unassigned"
                        : x.Department.Trim(),

                    MeterMake: string.IsNullOrWhiteSpace(x.MeterType)
                        ? "Unassigned"
                        : x.MeterType.Trim(),

                    Cycle: string.IsNullOrWhiteSpace(x.Cycle)
                        ? "Unassigned"
                        : x.Cycle.Trim()
                ))
                .ToList();

            // MAIN TITLE

            int maxCycles = cmriRecords
                .GroupBy(x => x.Department, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Select(x => x.Cycle)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count())
                .DefaultIfEmpty(1)
                .Max();

            maxCycles = Math.Max(1, maxCycles);

            int lastColumn = 2 + maxCycles + 2;

            ws.Range(2, 2, 3, lastColumn).Merge();

            ws.Cell(2, 2).Value = "CMRI DOWNLOAD - DEPARTMENT & CYCLE SUMMARY";

            var title = ws.Range(2, 2, 3, lastColumn);

            title.Style.Fill.BackgroundColor = Palette.Navy;
            title.Style.Font.FontColor = Palette.White;
            title.Style.Font.Bold = true;
            title.Style.Font.FontSize = 16;

            title.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

            title.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            title.Style.Alignment.Indent = 1;

            ws.Row(2).Height = 25;
            ws.Row(3).Height = 20;

            // GENERATED DATE

            ws.Range(4, 2, 4, lastColumn).Merge();

            ws.Cell(4, 2).Value = $"GENERATED: {DateTime.Now:dd MMM yyyy HH:mm}";

            ws.Range(4, 2, 4, lastColumn).Style.Font.FontColor = Palette.Grey;

            ws.Range(4, 2, 4, lastColumn).Style.Font.Italic = true;

            ws.Range(4, 2, 4, lastColumn).Style.Font.FontSize = 9;

            // =========================================================
            // TOTAL CMRI RECORDS
            // =========================================================

            int totalCmriRecords = cmriRecords.Count;

            ws.Range(5, 2, 5, lastColumn).Merge();

            ws.Cell(5, 2).Value = $"TOTAL CMRI RECORDS: {totalCmriRecords:#,##0}";

            ws.Range(5, 2, 5, lastColumn).Style.Fill.BackgroundColor = Palette.LightOrange;

            ws.Range(5, 2, 5, lastColumn).Style.Font.Bold = true;

            ws.Range(5, 2, 5, lastColumn).Style.Font.FontColor = Palette.Orange;

            ws.Range(5, 2, 5, lastColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

            ws.Range(5, 2, 5, lastColumn).Style.Alignment.Indent = 1;

            ws.Row(5).Height = 23;

            // =========================================================
            // DEPARTMENT-WISE CMRI SUMMARY
            // =========================================================

            var departments = cmriRecords
                .Select(x => x.Department)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int currentRow = 7;

            if (departments.Count == 0)
            {
                ws.Range(7, 2, 8, lastColumn).Merge();

                ws.Cell(7, 2).Value = "No CMRI records available";

                ws.Range(7, 2, 8, lastColumn).Style.Font.FontColor = Palette.Grey;

                ws.Range(7, 2, 8, lastColumn).Style.Font.Italic = true;

                ws.Range(7, 2, 8, lastColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                ws.Range(7, 2, 8, lastColumn).Style.Fill.BackgroundColor = Palette.LightGrey;
            }
            else
            {
                foreach (var department in departments)
                {
                    var departmentRecords = cmriRecords
                        .Where(x => string.Equals(x.Department, department, StringComparison.OrdinalIgnoreCase))
                        .Select(x => (Department: x.Department, MeterMake: x.MeterMake, Cycle: x.Cycle
                        ))
                        .ToList();

                    // Reuse the existing Summary sheet table writer.
                    // Same department / meter make / cycle / grand total layout.

                    int departmentEndRow = WriteDepartmentWiseCycleTable(ws, currentRow, 2, department, "CMRI DOWNLOADED", departmentRecords, Palette.Orange, Palette.LightOrange);

                    currentRow = departmentEndRow + 2;
                }
            }

            // FINAL FORMATTING

            var usedRange = ws.RangeUsed();

            if (usedRange != null)
            {
                usedRange.Style.Font.FontName = BodyFont;

                usedRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            }

            ws.Column(1).Width = 3;

            ws.SheetView.FreezeRows(5);
        }

        // DEPARTMENT COMPANY HEADER

        private static void WriteDepartmentCompanyHeader(IXLWorksheet ws, int row, int firstColumn, int lastColumn, string company, XLColor accent)
        {
            var range = ws.Range(row, firstColumn, row, lastColumn);

            range.Merge();

            range.FirstCell().Value = company;

            range.Style
                .Fill
                .BackgroundColor = accent;

            range.Style
                .Font
                .FontColor = Palette.White;

            range.Style
                .Font
                .Bold = true;

            range.Style
                .Font
                .FontSize = 10.5;

            range.Style
                .Alignment
                .Horizontal = XLAlignmentHorizontalValues.Left;

            range.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;

            range.Style
                .Alignment
                .Indent = 1;

            range.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            range.Style
                .Border
                .OutsideBorderColor = accent;


            ws.Row(row).Height = 21;
        }

        // DETAIL SHEET FORMATTING

        private static void FormatDataSheet(IXLWorksheet ws, int columnCount, string tableName)
        {
            ws.ShowGridLines = false;

            var usedRange = ws.RangeUsed();

            if (usedRange == null)
            {
                return;
            }


            usedRange.Style
                .Font
                .FontName = BodyFont;

            usedRange.Style
                .Font
                .FontSize = 10;

            usedRange.Style
                .Border
                .OutsideBorder = XLBorderStyleValues.Thin;

            usedRange.Style
                .Border
                .OutsideBorderColor = Palette.Border;

            usedRange.Style
                .Border
                .InsideBorder = XLBorderStyleValues.Hair;

            usedRange.Style
                .Border
                .InsideBorderColor = Palette.Border;

            usedRange.Style
                .Alignment
                .Vertical = XLAlignmentVerticalValues.Center;


            if (usedRange.RowCount() >= 1)
            {
                var table = usedRange.CreateTable();

                table.Name = MakeSafeTableName(tableName);

                table.Theme = XLTableTheme.TableStyleLight9;

                table.ShowAutoFilter = true;
            }


            ws.Columns().AdjustToContents();


            for (int i = 1; i <= columnCount; i++)
            {
                if (ws.Column(i).Width > 45)
                {
                    ws.Column(i).Width = 45;
                }

                if (ws.Column(i).Width < 12)
                {
                    ws.Column(i).Width = 12;
                }
            }


            ws.Row(1).Height = 22;
        }

        private static string MakeSafeTableName(string value)
        {
            var chars = value
                    .Where(c => char.IsLetterOrDigit(c) || c == '_')
                    .ToArray();

            var result = new string(chars);

            if (string.IsNullOrWhiteSpace(result))
            {
                result = "DashboardData";
            }


            if (char.IsDigit(result[0]))
            {
                result = "_" + result;
            }


            if (result.Length > 200)
            {
                result = result[..200];
            }


            return result;
        }
    }
}