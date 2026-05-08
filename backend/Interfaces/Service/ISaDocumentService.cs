/*
 * Interface overview: ISaDocumentService manages generation of the System Architecture (SA) document,
 * feeding progress back into the reporting job registry.
 * Methods:
 *   - GenerateSaDocumentAsync(fileId, job): Produces the SA document and updates the supplied job.
 */
using CodeUpdateAIBackEnd.Models;
using System.Threading.Tasks;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// SAÔºàÁ≥ªÁµ±Ë????∂Ê?ÔºâÊ?‰ª∂Áî¢?üÊ??ô‰??¢„Ä?    /// </summary>
    public interface ISaDocumentService
    {
        /// <summary>
        /// ?πÊ? fileId ?üÂ? SA ?á‰ª∂?¢Á?ÊµÅÁ?Ôºå‰∏¶?ûÂ†±?≥Ê?ÂÆ?Job??        /// </summary>
        Task GenerateSaDocumentAsync(string fileId, ReportJob job);
    }
}


