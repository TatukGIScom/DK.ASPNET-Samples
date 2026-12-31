/* CustomDraw sample - demonstrates drawing your own graphics over the map with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - the current time written in the top left corner of the map on every paint
     - a semi-transparent yellow ellipse with a red outline drawn over the map
     - drawing with the canvas of the map renderer, so it works with every renderer (GDI+ on Windows, SkiaSharp
       on Windows and Linux)

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.AfterPaintRenderer: an event called after the map is drawn, with the renderer
     - TGIS_RendererAbstract.CanvasFont, CanvasPen, CanvasBrush: the font, outline and fill of the canvas
     - CanvasTextExtent, CanvasDrawText, CanvasDrawEllipse: measuring and drawing text and shapes
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Drawing;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.CustomDraw
{
    /// <summary>
    /// CustomDraw page: a map of Wisconsin with the current time and an ellipse drawn over it.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Prepares the viewer: the map is opened on Load and the graphics are drawn after each paint.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            GIS.AfterPaintRenderer += GIS_AfterPaintRenderer;
        }

        /// <summary>
        /// Draws the time and the ellipse with the canvas of the renderer, after the map is drawn.
        /// </summary>
        /// <param name="_sender">the viewer</param>
        /// <param name="_e">event data with the renderer of the paint</param>
        private void GIS_AfterPaintRenderer(object _sender, TGIS_RendererEventArgs _e)
        {
            TGIS_RendererAbstract rdr = _e.Renderer;

            // texts: no fill behind them
            rdr.CanvasBrush.Style = TGIS_BrushStyle.Clear;
            drawText(rdr, "Current time", "Arial", 10, TGIS_Color.Green, 10, 10);
            drawText(rdr, DateTime.Now.ToString(), "Arial", 12, TGIS_Color.Red, 10, 25);

            // a wide semi-transparent yellow outline, then a thin red one over it
            rdr.CanvasPen.Style = TGIS_PenStyle.Solid;
            rdr.CanvasPen.Color = TGIS_Color.FromARGB(128, 255, 255, 0);
            rdr.CanvasPen.Width = 15;
            rdr.CanvasDrawEllipse(100, 100, 200, 100);
            rdr.CanvasPen.Color = TGIS_Color.Red;
            rdr.CanvasPen.Width = 1;
            rdr.CanvasDrawEllipse(100, 100, 200, 100);
        }

        /// <summary>
        /// Writes a text with its top left corner at a point of the map.
        /// </summary>
        /// <param name="_rdr">renderer of the paint</param>
        /// <param name="_text">text to write</param>
        /// <param name="_font">font name; the renderer uses a default font when it is not installed</param>
        /// <param name="_size">font size in points</param>
        /// <param name="_color">text color</param>
        /// <param name="_x">left, in pixels</param>
        /// <param name="_y">top, in pixels</param>
        private static void drawText(TGIS_RendererAbstract _rdr, string _text, string _font, int _size,
                                     TGIS_Color _color, int _x, int _y)
        {
            _rdr.CanvasFont.Name = _font;
            _rdr.CanvasFont.Size = _size;
            _rdr.CanvasFont.Color = _color;
            Point size = _rdr.CanvasTextExtent(_text);
            _rdr.CanvasDrawText(new Rectangle(_x, _y, size.X, size.Y), _text);
        }

        /// <summary>
        /// Opens the Wisconsin project when the viewer is created.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">event data</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\locate.ttkgp"));
        }
    }
}
