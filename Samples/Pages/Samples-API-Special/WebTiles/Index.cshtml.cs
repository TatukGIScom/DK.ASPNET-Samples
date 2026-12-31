using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace Samples.Pages.Samples_API_Special.WebTiles
{
    /// <summary>
    /// WebTiles page: describes the tile service of the library (Startup: AddGisTiles, MapGisTiles), its endpoints
    /// and the map clients that show its tiles.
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
        /// Shows the page; the tiles come from the PolandTiles page.
        /// </summary>
        public void OnGet()
        {

        }
    }
}
