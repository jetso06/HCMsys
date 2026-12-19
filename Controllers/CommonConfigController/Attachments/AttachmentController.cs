
using HCMSys.Models.CommonConfigModel.Attachments;
using Microsoft.AspNetCore.Mvc;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HCMSys.Controllers.CommonConfigController.Attachments
{
    [Route("CommonConfig/Attachments")]
    public class AttachmentController : Controller
    {
        private readonly IWebHostEnvironment _environment;

        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public AttachmentController(IWebHostEnvironment environment)
        {
            _environment = environment;
        }

        private string ConfigurationPath =>
            Path.Combine(
                _environment.ContentRootPath,
                "CommonConfig",
                "AttachmentConfig",
                "attachment-config.json"
            );

        [HttpGet("Configuration")]
        public IActionResult Configuration()
        {
            try
            {
                if (!System.IO.File.Exists(ConfigurationPath))
                {
                    return NotFound(
                        "Attachment configuration was not found."
                    );
                }

                var json = System.IO.File.ReadAllText(ConfigurationPath);

                if (string.IsNullOrWhiteSpace(json))
                {
                    return BadRequest(
                        $"Attachment configuration is empty. Expected file: {ConfigurationPath}"
                    );
                }

                var configuration =
                    JsonSerializer.Deserialize<AttachmentModel>(
                        json,
                        _jsonOptions
                    );

                if (configuration == null ||
                    configuration.Headers.Count == 0)
                {
                    return BadRequest(
                        "Invalid attachment configuration."
                    );
                }

                return Ok(configuration);
            }
            catch (JsonException ex)
            {
                return BadRequest(
                    $"JSON Error: {ex.Message} " +
                    $"Line: {ex.LineNumber}, Position: {ex.BytePositionInLine}"
                );
            }
            catch (Exception)
            {
                return StatusCode(
                    500,
                    "Unable to load attachment configuration."
                );
            }
        }
    }
}
