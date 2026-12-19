
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace HCMSys.Models.CommonConfigModel.Attachments
{
    public class AttachmentModel
    {
        [JsonPropertyName("headers")]
        public List<AttachmentHeaderModel> Headers { get; set; } = new();

        [JsonPropertyName("fileRestrictions")]
        public AttachmentFileRestrictionsModel FileRestrictions { get; set; } = new();
    }

    public class AttachmentHeaderModel
    {
        [JsonPropertyName("field")]
        public string Field { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;

        [JsonPropertyName("options")]
        public List<string> Options { get; set; } = new();

        [JsonPropertyName("requiredWhen")]
        public AttachmentRequiredWhenModel? RequiredWhen { get; set; }
    }

    public class AttachmentRequiredWhenModel
    {
        [JsonPropertyName("field")]
        public string Field { get; set; } = string.Empty;

        [JsonPropertyName("value")]
        public bool Value { get; set; }
    }

    public class AttachmentFileRestrictionsModel
    {
        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; }

        [JsonPropertyName("fileTypes")]
        public List<AttachmentFileTypeModel> FileTypes { get; set; } = new();
    }

    public class AttachmentFileTypeModel
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("extensions")]
        public List<string> Extensions { get; set; } = new();

        [JsonPropertyName("maxSizeMB")]
        public int MaxSizeMB { get; set; }
    }
}
