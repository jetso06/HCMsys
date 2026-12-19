
namespace HCMSys.Models.Common
{
    public class AttachmentConfig
    {
        public FileRestrictions FileRestrictions { get; set; } = new();
    }

    public class FileRestrictions
    {
        public bool Enabled { get; set; } = true;

        public List<AttachmentFileType> FileTypes { get; set; } = new();
    }

    public class AttachmentFileType
    {
        public string Name { get; set; } = "";

        public List<string> Extensions { get; set; } = new();

        public int MaxSizeMB { get; set; }
    }
}
