
using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Reporting.NETCore;

namespace HCMSys.Controllers
{
    public class ReportCenterController : Controller
    {
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;

        private readonly string _configPath;

        public ReportCenterController(
            IWebHostEnvironment environment,
            IConfiguration configuration)
        {
            _environment = environment;
            _configuration = configuration;

            _configPath = Path.Combine(
                _environment.WebRootPath,
                "ReportCenter",
                "report-center.json");
        }

        // ------------------------------------------
        // LOAD REPORT CENTER CONFIGURATION
        // ------------------------------------------

        private async Task<JsonDocument?> LoadConfigAsync()
        {
            if (!System.IO.File.Exists(_configPath))
                return null;

            await using var stream = System.IO.File.OpenRead(_configPath);

            return await JsonDocument.ParseAsync(stream);
        }

        private static JsonElement FindReport(
            JsonElement root,
            string id)
        {
            return root
                .GetProperty("page")
                .GetProperty("reports")
                .EnumerateArray()
                .FirstOrDefault(report =>
                    string.Equals(
                        report.GetProperty("id").GetString(),
                        id,
                        StringComparison.OrdinalIgnoreCase));
        }

        // ------------------------------------------
        // REPORT CENTER INDEX
        // ------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            using var document = await LoadConfigAsync();

            if (document == null)
                return NotFound("Report Center configuration was not found.");

            return View(document.RootElement.Clone());
        }

        // ------------------------------------------
        // REPORT PREVIEW
        // ------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Preview(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("Report ID is required.");

            using var document = await LoadConfigAsync();

            if (document == null)
                return NotFound("Report Center configuration was not found.");

            var report = FindReport(document.RootElement, id);

            if (report.ValueKind == JsonValueKind.Undefined)
                return NotFound("The requested report is not configured.");

            ViewBag.ReportId = report.GetProperty("id").GetString();
            ViewBag.ReportName = report.GetProperty("name").GetString();
            ViewBag.ConfigJson = document.RootElement.GetRawText();

            return View();
        }

        // ------------------------------------------
        // GENERATE REPORT
        // ------------------------------------------

        [HttpGet]
        public async Task<IActionResult> GenerateReport(
            string id,
            string? format = null,
            bool download = false)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("Report ID is required.");

            using var document = await LoadConfigAsync();

            if (document == null)
                return NotFound("Report Center configuration was not found.");

            var root = document.RootElement;
            var reportConfig = FindReport(root, id);

            if (reportConfig.ValueKind == JsonValueKind.Undefined)
                return NotFound("The requested report is not configured.");

            // 1. Read report settings from JSON.

            var headerId = reportConfig.GetProperty("headerId").GetInt32();

            var reportName = reportConfig.GetProperty("name").GetString()
                             ?? "Report";

            var settings = reportConfig.GetProperty("reportSettings");

            var rdlcFile = settings.GetProperty("rdlcFile").GetString();

            var storedProcedure = settings.GetProperty("storedProcedure").GetString();

            var dataSetName = settings.GetProperty("dataSetName").GetString();

            var parameterName = settings.GetProperty("parameterName").GetString();

            var parameterValue = headerId.ToString();

            var connectionName = settings.GetProperty("connectionStringName").GetString();

            // 2. Validate the requested export format against JSON.

            var selectedFormat = format;

            if (string.IsNullOrWhiteSpace(selectedFormat))
            {
                selectedFormat = reportConfig
                    .GetProperty("defaultExportFormat")
                    .GetString();
            }

            var formats = root
                .GetProperty("page")
                .GetProperty("exportFormats");

            var exportFormat = formats.EnumerateArray()
                .FirstOrDefault(item =>
                    string.Equals(
                        item.GetProperty("value").GetString(),
                        selectedFormat,
                        StringComparison.OrdinalIgnoreCase));

            if (exportFormat.ValueKind == JsonValueKind.Undefined)
                return BadRequest("This export format is not configured.");

            var renderFormat = exportFormat.GetProperty("renderFormat").GetString();
            var contentType = exportFormat.GetProperty("contentType").GetString();
            var extension = exportFormat.GetProperty("extension").GetString();

            if (string.IsNullOrWhiteSpace(renderFormat) ||
                string.IsNullOrWhiteSpace(contentType) ||
                string.IsNullOrWhiteSpace(extension))
            {
                return BadRequest("Export format configuration is incomplete.");
            }

            // 3. Get database connection.

            var connectionString =
                _configuration.GetConnectionString(connectionName ?? "");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return StatusCode(
                    500,
                    $"Database connection '{connectionName}' is missing.");
            }

            // 4. Locate RDLC file.

            if (string.IsNullOrWhiteSpace(rdlcFile) ||
                !string.Equals(
                    Path.GetFileName(rdlcFile),
                    rdlcFile,
                    StringComparison.Ordinal))
            {
                return BadRequest("Invalid RDLC filename configuration.");
            }

            var reportsDirectory = Path.Combine(
                _environment.ContentRootPath,
                "Reports");

            var reportPath = Path.Combine(reportsDirectory, rdlcFile);

            if (!System.IO.File.Exists(reportPath))
                return NotFound($"RDLC report '{rdlcFile}' was not found.");

            // 5. Execute stored procedure.

            var dataTable = new DataTable();

            await using (var connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();

                await using var command =
                    new SqlCommand(storedProcedure, connection);

                command.CommandType = CommandType.StoredProcedure;

                command.Parameters.Add(
                    "@iHeaderId",
                    SqlDbType.Int).Value = headerId;

                await using var reader = await command.ExecuteReaderAsync();

                dataTable.Load(reader);
            }

            if (dataTable.Rows.Count == 0)
            {
                return NotFound(
                    $"No {reportName} data found for Header ID {headerId}.");
            }

            // 6. Load RDLC report.

            var report = new LocalReport
            {
                ReportPath = reportPath
            };

            report.DataSources.Add(
                new ReportDataSource(dataSetName!, dataTable));

            // 7. Set report parameter.

            report.SetParameters(
                new ReportParameter(
                    parameterName!,
                    parameterValue));

            // 8. Render requested format.

            var fileBytes = report.Render(renderFormat);

            var safeReportName = string.Concat(
                reportName.Split(Path.GetInvalidFileNameChars()));

            var fileName =
                $"{safeReportName}_{headerId}{extension}";

            // 9. Download or display inline.

            if (download ||
                !string.Equals(
                    renderFormat,
                    "PDF",
                    StringComparison.OrdinalIgnoreCase))
            {
                return File(
                    fileBytes,
                    contentType,
                    fileName);
            }

            return File(fileBytes, contentType);
        }
    }
}
