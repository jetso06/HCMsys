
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

        public ReportCenterController(
            IWebHostEnvironment environment,
            IConfiguration configuration)
        {
            _environment = environment;
            _configuration = configuration;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var configPath = Path.Combine(
                _environment.WebRootPath,
                "ReportCenter",
                "report-center.json");

            if (!System.IO.File.Exists(configPath))
                return NotFound("Report Center configuration was not found.");

            await using var stream = System.IO.File.OpenRead(configPath);
            using var document = await JsonDocument.ParseAsync(stream);

            return View(document.RootElement.Clone());
        }

        [HttpGet]
        public async Task<IActionResult> Preview(string id)
        {
            var configPath = Path.Combine(
                _environment.WebRootPath,
                "ReportCenter",
                "report-center.json");

            if (!System.IO.File.Exists(configPath))
                return NotFound("Report Center configuration was not found.");

            await using var stream = System.IO.File.OpenRead(configPath);
            using var document = await JsonDocument.ParseAsync(stream);

            var reports = document.RootElement
                .GetProperty("page")
                .GetProperty("reports");

            var report = reports.EnumerateArray()
                .FirstOrDefault(item =>
                    string.Equals(
                        item.GetProperty("id").GetString(),
                        id,
                        StringComparison.OrdinalIgnoreCase));

            if (report.ValueKind == JsonValueKind.Undefined)
                return NotFound("The requested report is not configured.");

            ViewBag.ReportId = id;
            ViewBag.ReportName = report.GetProperty("name").GetString();
            ViewBag.ConfigJson = document.RootElement.GetRawText();

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GenerateReport(
            int headerId = 41,
            string format = "PDF",
            bool download = false)
        {
            // 1. Validate the requested export format.
            var exportFormats = new Dictionary<string, (string ContentType, string Extension)>(
                StringComparer.OrdinalIgnoreCase)
            {
                ["PDF"] = ("application/pdf", ".pdf"),

                ["EXCELOPENXML"] = (
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    ".xlsx"),

                ["WORDOPENXML"] = (
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    ".docx")
            };

            if (!exportFormats.TryGetValue(format, out var export))
                return BadRequest("This export format is not supported yet.");

            // 2. Get database connection from User Secrets.
            var connectionString =
                _configuration.GetConnectionString("LoanRequestConnection");

            if (string.IsNullOrWhiteSpace(connectionString))
                return StatusCode(500, "Loan Request database connection is missing.");

            // 3. Locate the RDLC file.
            var reportPath = Path.Combine(
                _environment.ContentRootPath,
                "Reports",
                "loan_request.rdlc");

            if (!System.IO.File.Exists(reportPath))
                return NotFound("Loan Request RDLC file was not found.");

            // 4. Execute the stored procedure.
            var dataTable = new DataTable();

            await using (var connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();

                await using var command =
                    new SqlCommand("dbo.sp_PrintLoanRequest", connection);

                command.CommandType = CommandType.StoredProcedure;

                command.Parameters.Add("@iHeaderId", SqlDbType.Int).Value = headerId;

                await using var reader = await command.ExecuteReaderAsync();

                dataTable.Load(reader);
            }

            if (dataTable.Rows.Count == 0)
                return NotFound(
                    $"No Loan Request data found for Header ID {headerId}.");

            // 5. Load the RDLC report.
            var report = new LocalReport
            {
                ReportPath = reportPath
            };

            report.DataSources.Add(
                new ReportDataSource("DataSet1", dataTable));

            // 6. Supply the report parameter.
            report.SetParameters(
                new ReportParameter("iHeaderId", headerId.ToString()));

            // 7. Render in the requested format.
            var fileBytes = report.Render(format);

            var fileName =
                $"LoanRequest_{headerId}{export.Extension}";

            // 8. Download Excel and Word, or when explicitly requested.
            if (download || !format.Equals(
                    "PDF", StringComparison.OrdinalIgnoreCase))
            {
                return File(
                    fileBytes,
                    export.ContentType,
                    fileName);
            }

            // Display PDF inside the browser.
            return File(fileBytes, export.ContentType);
        }
    }
}
