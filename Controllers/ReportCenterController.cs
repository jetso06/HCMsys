
using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Reporting.NETCore;

namespace HCMSys.Controllers
{
    public class ReportCenterController : Controller
    {
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;
        private readonly string _indexPath;
        private readonly string _commonConfigPath;
        private readonly string _reportConfigPath;

        // Loan Request stored procedure is maintained here.
        private const string LoanRequestStoredProcedure =
            "dbo.sp_PrintLoanRequest";

        public ReportCenterController(
            IWebHostEnvironment environment,
            IConfiguration configuration)
        {
            _environment = environment;
            _configuration = configuration;

            _indexPath = Path.Combine(
                _environment.WebRootPath,
                "ReportCenter",
                "report-index.json");

            _commonConfigPath = Path.Combine(
                _environment.WebRootPath,
                "ReportCenter",
                "report-center.json");

            _reportConfigPath = Path.Combine(
                _environment.ContentRootPath,
                "ReportCenterConfigs",
                "report-configurations.json");
        }

        private static async Task<JsonDocument?> LoadJsonAsync(string path)
        {
            if (!System.IO.File.Exists(path))
                return null;

            await using FileStream stream = System.IO.File.OpenRead(path);

            return await JsonDocument.ParseAsync(stream);
        }

        private static JsonElement FindReport(JsonElement root, string id)
        {
            if (!root.TryGetProperty("reports", out JsonElement reports) ||
                reports.ValueKind != JsonValueKind.Array)
            {
                return default;
            }

            foreach (JsonElement report in reports.EnumerateArray())
            {
                if (report.TryGetProperty("id", out JsonElement reportId) &&
                    string.Equals(
                        reportId.GetString(),
                        id,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return report;
                }
            }

            return default;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            using JsonDocument? indexDocument =
                await LoadJsonAsync(_indexPath);

            using JsonDocument? commonDocument =
                await LoadJsonAsync(_commonConfigPath);

            if (indexDocument == null)
                return NotFound("Report Index configuration was not found.");

            if (commonDocument == null)
                return NotFound("Report Center configuration was not found.");

            JsonElement indexPage =
                indexDocument.RootElement.GetProperty("page");

            JsonElement commonPage =
                commonDocument.RootElement.GetProperty("page");

            JsonObject combined = new JsonObject
            {
                ["page"] = new JsonObject
                {
                    ["title"] =
                        commonPage.TryGetProperty(
                            "title",
                            out JsonElement title)
                            ? title.GetString()
                            : "Report Center",

                    ["reports"] =
                        indexPage.TryGetProperty(
                            "reports",
                            out JsonElement reports)
                            ? JsonNode.Parse(reports.GetRawText())
                            : new JsonArray(),

                    ["exportFormats"] =
                        commonPage.TryGetProperty(
                            "exportFormats",
                            out JsonElement formats)
                            ? JsonNode.Parse(formats.GetRawText())
                            : new JsonArray(),

                    ["layouts"] =
                        commonPage.TryGetProperty(
                            "layouts",
                            out JsonElement layouts)
                            ? JsonNode.Parse(layouts.GetRawText())
                            : new JsonArray(),

                    ["actions"] =
                        commonPage.TryGetProperty(
                            "actions",
                            out JsonElement actions)
                            ? JsonNode.Parse(actions.GetRawText())
                            : new JsonArray()
                }
            };

            return View(combined);
        }

        // =========================================================
        // PREVIEW
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Preview(
            string id,
            int? headerId = null)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("Report ID is required.");

            // Loan Request requires a dynamic Header ID.
            if (string.Equals(
                    id,
                    "LoanRequest",
                    StringComparison.OrdinalIgnoreCase))
            {
                if (!headerId.HasValue || headerId.Value <= 0)
                {
                    return BadRequest(
                        "A valid Header ID is required for the Loan Request report.");
                }
            }

            using JsonDocument? indexDocument =
                await LoadJsonAsync(_indexPath);

            using JsonDocument? configDocument =
                await LoadJsonAsync(_reportConfigPath);

            using JsonDocument? commonDocument =
                await LoadJsonAsync(_commonConfigPath);

            if (indexDocument == null ||
                configDocument == null ||
                commonDocument == null)
            {
                return NotFound("Report configuration was not found.");
            }

            JsonElement report = FindReport(
                indexDocument.RootElement.GetProperty("page"),
                id);

            if (report.ValueKind == JsonValueKind.Undefined)
                return NotFound("Report is not available in the Index.");

            JsonElement definition = FindReport(
                configDocument.RootElement,
                id);

            if (definition.ValueKind == JsonValueKind.Undefined)
                return NotFound("Report configuration was not found.");

            ViewBag.ReportId = id;
            ViewBag.HeaderId = headerId;

            ViewBag.ReportName =
                report.TryGetProperty(
                    "name",
                    out JsonElement name)
                    ? name.GetString()
                    : id;

            ViewBag.ConfigJson =
                configDocument.RootElement.GetRawText();

            ViewBag.CommonConfigJson =
                commonDocument.RootElement.GetRawText();

            return View();
        }

        // =========================================================
        // GENERATE REPORT
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> GenerateReport(
            string id,
            int? headerId = null,
            string? format = null,
            bool download = false)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("Report ID is required.");

            using JsonDocument? configDocument =
                await LoadJsonAsync(_reportConfigPath);

            using JsonDocument? commonDocument =
                await LoadJsonAsync(_commonConfigPath);

            if (configDocument == null || commonDocument == null)
            {
                return NotFound("Report configuration was not found.");
            }

            JsonElement reportConfig = FindReport(
                configDocument.RootElement,
                id);

            if (reportConfig.ValueKind == JsonValueKind.Undefined)
                return NotFound("The requested report is not configured.");

            // -----------------------------------------------------
            // 2A. GET HEADER ID
            // -----------------------------------------------------

            int reportHeaderId;

            if (string.Equals(
                    id,
                    "LoanRequest",
                    StringComparison.OrdinalIgnoreCase))
            {
                // Loan Request uses the ID passed from Create Loan Request.
                if (!headerId.HasValue || headerId.Value <= 0)
                {
                    return BadRequest(
                        "A valid Header ID is required for the Loan Request report.");
                }

                reportHeaderId = headerId.Value;
            }
            else
            {
                // Other reports continue using their configured Header ID.
                if (!reportConfig.TryGetProperty(
                        "headerId",
                        out JsonElement headerIdElement) ||
                    !headerIdElement.TryGetInt32(out reportHeaderId) ||
                    reportHeaderId <= 0)
                {
                    return BadRequest(
                        "A valid headerId is required in report configuration.");
                }
            }

            // -----------------------------------------------------
            // 2B. READ RDLC CONFIGURATION
            // -----------------------------------------------------

            string? rdlcFile =
                reportConfig.TryGetProperty(
                    "rdlcFile",
                    out JsonElement rdlcElement)
                    ? rdlcElement.GetString()
                    : null;

            string? dataSourceType =
                reportConfig.TryGetProperty(
                    "dataSourceType",
                    out JsonElement sourceElement)
                    ? sourceElement.GetString()
                    : null;

            JsonElement formats =
                commonDocument.RootElement
                    .GetProperty("page")
                    .GetProperty("exportFormats");

            string selectedFormat =
                string.IsNullOrWhiteSpace(format)
                    ? "PDF"
                    : format;

            JsonElement exportFormat = default;

            foreach (JsonElement item in formats.EnumerateArray())
            {
                if (item.TryGetProperty(
                        "value",
                        out JsonElement value) &&
                    string.Equals(
                        value.GetString(),
                        selectedFormat,
                        StringComparison.OrdinalIgnoreCase))
                {
                    exportFormat = item;
                    break;
                }
            }

            if (exportFormat.ValueKind == JsonValueKind.Undefined)
                return BadRequest("This export format is not configured.");

            string? renderFormat =
                exportFormat.GetProperty("renderFormat").GetString();

            string? contentType =
                exportFormat.GetProperty("contentType").GetString();

            string? extension =
                exportFormat.GetProperty("extension").GetString();

            if (string.IsNullOrWhiteSpace(renderFormat) ||
                string.IsNullOrWhiteSpace(contentType) ||
                string.IsNullOrWhiteSpace(extension))
            {
                return BadRequest(
                    "Export format configuration is incomplete.");
            }

            if (string.IsNullOrWhiteSpace(rdlcFile) ||
                !string.Equals(
                    Path.GetFileName(rdlcFile),
                    rdlcFile,
                    StringComparison.Ordinal))
            {
                return BadRequest("Invalid RDLC filename configuration.");
            }

            string reportPath = Path.Combine(
                _environment.ContentRootPath,
                "Reports",
                rdlcFile);

            if (!System.IO.File.Exists(reportPath))
            {
                return NotFound(
                    $"RDLC report '{rdlcFile}' was not found.");
            }

            if (string.Equals(
                    dataSourceType,
                    "Pending",
                    StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(
                    "The data retrieval configuration for this report has not been completed.");
            }

            if (!string.Equals(
                    dataSourceType,
                    "StoredProcedure",
                    StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(
                    "Unsupported report data source type.");
            }

            // -----------------------------------------------------
            // 2C. GET STORED PROCEDURE
            // -----------------------------------------------------

            string? storedProcedure;

            if (string.Equals(
                    id,
                    "LoanRequest",
                    StringComparison.OrdinalIgnoreCase))
            {
                // Loan Request stored procedure comes from controller.
                storedProcedure = LoanRequestStoredProcedure;
            }
            else
            {
                // Other reports continue reading from JSON.
                storedProcedure =
                    reportConfig.TryGetProperty(
                        "storedProcedure",
                        out JsonElement procedureElement)
                        ? procedureElement.GetString()
                        : null;
            }

            string? dataSetName =
                reportConfig.TryGetProperty(
                    "dataSetName",
                    out JsonElement datasetElement)
                    ? datasetElement.GetString()
                    : null;

            string? databaseParameterName =
                reportConfig.TryGetProperty(
                    "databaseParameterName",
                    out JsonElement dbParameterElement)
                    ? dbParameterElement.GetString()
                    : null;

            string? parameterName =
                reportConfig.TryGetProperty(
                    "parameterName",
                    out JsonElement parameterElement)
                    ? parameterElement.GetString()
                    : null;

            string? connectionName =
                reportConfig.TryGetProperty(
                    "connectionStringName",
                    out JsonElement connectionElement)
                    ? connectionElement.GetString()
                    : null;

            if (string.IsNullOrWhiteSpace(storedProcedure) ||
                string.IsNullOrWhiteSpace(dataSetName) ||
                string.IsNullOrWhiteSpace(databaseParameterName) ||
                string.IsNullOrWhiteSpace(parameterName))
            {
                return BadRequest(
                    "Report database configuration is incomplete.");
            }

            // -----------------------------------------------------
            // 2D. CONNECT TO DATABASE AND EXECUTE STORED PROCEDURE
            // -----------------------------------------------------

            // Use the common database connection for all reports.
            string? connectionString =
                _configuration.GetConnectionString("DefaultConnection");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return StatusCode(
                    500,
                    "DefaultConnection is missing from appsettings.json.");
            }

            DataTable dataTable = new DataTable();

            await using (SqlConnection connection =
                new SqlConnection(connectionString))
            {
                await connection.OpenAsync();

                await using SqlCommand command =
                    new SqlCommand(storedProcedure, connection);

                command.CommandType = CommandType.StoredProcedure;

                command.Parameters.Add(
                    databaseParameterName,
                    SqlDbType.Int).Value = reportHeaderId;

                await using SqlDataReader reader =
                    await command.ExecuteReaderAsync();

                dataTable.Load(reader);
            }

            if (dataTable.Rows.Count == 0)
                return NotFound("No report data was found.");

            // -----------------------------------------------------
            // 2E. LOAD RDLC AND RENDER REPORT
            // -----------------------------------------------------

            LocalReport localReport = new LocalReport
            {
                ReportPath = reportPath
            };

            localReport.DataSources.Add(
                new ReportDataSource(dataSetName, dataTable));

            localReport.SetParameters(
                new ReportParameter(
                    parameterName,
                    reportHeaderId.ToString()));

            byte[] fileBytes = localReport.Render(renderFormat);

            string fileName =
                $"{id}_{reportHeaderId}{extension}";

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
