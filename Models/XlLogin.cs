namespace AutoPhotoEditor.Models
{
    public class XlLogin
    {
        public int ApiVersion { get; set; }
        public string ProgramName { get; set; } = string.Empty;
        public string Database { get; set; } = string.Empty;
        public string OpeIdent { get; set; } = string.Empty;
        public int WithoutInterface { get; set; } = 0;
    }
}
