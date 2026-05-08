namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// Request payload for creating a downloadable archive from an existing output directory.
    /// </summary>
    public class CreateDownloadRequest
    {
        /// <summary>
        /// Absolute path to the output directory that should be zipped and registered as a conversion result.
        /// </summary>
        public string OutputDirectory { get; set; } = string.Empty;

        /// <summary>
        /// Optional conversion identifier; when omitted the controller will generate a new one.
        /// </summary>
        public string? ConversionId { get; set; }
    }
}
