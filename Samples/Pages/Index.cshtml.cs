using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace Samples.Pages
{
    /// <summary>
    /// Home page of the samples: the list of the sample groups and the notes about Windows and Linux.
    /// </summary>
    public class IndexModel : PageModel
    {
        /// <summary>
        /// Logger of the page (not used by the page).
        /// </summary>
        private readonly ILogger<IndexModel> _logger;

        /// <summary>
        /// Creates the page model.
        /// </summary>
        /// <param name="logger">logger of the page</param>
        public IndexModel(ILogger<IndexModel> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Shows the page; it has no server work.
        /// </summary>
        public void OnGet()
        {
            //HttpContext.Session?.SetString("SessionId", HttpContext.Session?.Id);
        }
    }
}
