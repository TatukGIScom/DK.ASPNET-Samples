/* SimpleEdit sample - demonstrates editing shapes and their attributes in the browser, with TatukGIS
   Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a layer of points, lines and polygons kept in an SQLite database; each visitor edits a copy of the data
       made for the browser session, so the files of the sample are not changed
     - a click on a shape shows its attributes in a form (text, whole number, float, number, yes/no, date)
     - "Edit mode" switches the map to edit mode: the shape is edited in the browser, without a request for
       each point
     - "Save" sends the edited geometry and the values of the form in one request; the server checks the
       values, writes the shape and its fields and saves the layer
     - the point and line buttons draw a new shape, "Delete" removes the chosen shape, "Cancel" ends editing
     - on Windows the layer reads the SQLite file directly, on Linux through ADO.NET (a second project file)

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.EditShape, EndEdit, Mode: edit a shape on the client
     - TGIS_ViewerWeb.EditCommitEvent, TGIS_EditCommitEventArgs.Write: the shape saved with GIS.CommitEdit
     - TGIS_LayerVector.Locate, GetShape, SetField, SaveData: find a shape, change its fields, save the layer
     - TGIS_Shape.MakeEditable, Delete: delete a shape
     - TGIS_ViewerWeb.ViewState and the session: the data copy of one visitor
*/

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.SimpleEdit
{
    /// <summary>
    /// SimpleEdit page: a layer of shapes edited in the browser with a form of attributes.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The Caption field of the chosen shape.
        /// </summary>
        [BindProperty]
        public string UserCaption { get; set; }
        /// <summary>
        /// The eText field of the chosen shape.
        /// </summary>
        [BindProperty]
        public string UserText { get; set; }
        /// <summary>
        /// The whole number field of the chosen shape.
        /// </summary>
        [BindProperty]
        public Int64 UserInt { get; set; }
        /// <summary>
        /// The float field of the chosen shape.
        /// </summary>
        [BindProperty]
        public double UserFloat { get; set; }
        /// <summary>
        /// The number field of the chosen shape.
        /// </summary>
        [BindProperty]
        public double UserNumber { get; set; }
        /// <summary>
        /// The yes/no field of the chosen shape.
        /// </summary>
        [BindProperty]
        public bool UserBool { get; set; }
        /// <summary>
        /// The date field of the chosen shape.
        /// </summary>
        [BindProperty]
        public DateTime UserDate { get; set; }
        /// <summary>
        /// The geometry of the chosen shape as WKT, posted back by the form.
        /// </summary>
        [BindProperty]
        public string ShapeWkt { get; set; }
        /// <summary>
        /// The uid of the chosen shape, 0 for none; posted back by the form.
        /// </summary>
        [BindProperty]
        public int ShapeUid { get; set; }
        /// <summary>
        /// The id of the viewer of the page, posted back by the form.
        /// </summary>
        [BindProperty]
        public string GISId { get; set; }

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Prepares the viewer with the data copy of this browser session and an empty form.
        /// </summary>
        public void OnGet()
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.ViewState[DATA_FOLDER] = WorkingCopy(); // the map opens this user's copy of the data
            GIS.Load += GIS_Load;
            GIS.Click += GIS_Click;
            GIS.EditCommitEvent += GIS_EditCommit; // Save on the page: GIS.CommitEdit
            GISId = GIS.Id;

            ClearFields();
        }

        /// <summary>
        /// Opens the project of the data copy (the SQLite file directly on Windows, through ADO.NET on Linux).
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            string dir = (string)GIS.ViewState[DATA_FOLDER]; // set by OnGet

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                GIS.Open(Path.Combine(dir, "TestEdit.ttkgp"));
            else
                GIS.Open(Path.Combine(dir, "TestEdit_adonet.ttkgp"));
        }

        /// <summary>
        /// ViewState key of the folder with this user's copy of the data.
        /// </summary>
        private const string DATA_FOLDER = "SimpleEditData";

        /// <summary>
        /// Session key of the name of this user's copy of the data.
        /// </summary>
        private const string SESSION_COPY = "SimpleEditCopy";

        /// <summary>
        /// Folder with the copies of the data, in the temporary folder of the system.
        /// </summary>
        private static readonly string COPIES = Path.Combine(Path.GetTempPath(), "TatukGIS_Samples_SimpleEdit");

        /// <summary>
        /// The data folder of this browser session: a copy of App_Data/SimpleEdit made at the first visit. Edits are
        /// saved there, so visitors do not change each other's data and the files of the sample stay as they are.
        /// Copies older than a day are deleted.
        /// </summary>
        /// <returns>full path of the folder</returns>
        private string WorkingCopy()
        {
            string name = HttpContext.Session.GetString(SESSION_COPY);
            if (!Guid.TryParse(name, out _))
            {
                name = Guid.NewGuid().ToString("N");
                HttpContext.Session.SetString(SESSION_COPY, name); // also keeps the session cookie
            }

            string dir = Path.Combine(COPIES, name);
            if (Directory.Exists(dir))
                return dir;

            removeOldCopies();

            // copy into a new folder first, then rename it: two first requests of one session never mix their files
            string src = Path.Combine(_gisService.ContentRootPath, "App_Data", "SimpleEdit");
            string tmp = dir + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Directory.CreateDirectory(tmp);
            foreach (string file in Directory.GetFiles(src))
                System.IO.File.Copy(file, Path.Combine(tmp, Path.GetFileName(file)));
            try
            {
                Directory.Move(tmp, dir);
            }
            catch (IOException) when (Directory.Exists(dir))
            {
                Directory.Delete(tmp, true); // the other request made the copy
            }
            return dir;
        }

        /// <summary>
        /// Deletes the data copies older than a day (their sessions ended long ago). A copy in use is left for the
        /// next time.
        /// </summary>
        private static void removeOldCopies()
        {
            if (!Directory.Exists(COPIES))
                return;
            DateTime oldest = DateTime.UtcNow.AddDays(-1);
            foreach (string dir in Directory.GetDirectories(COPIES))
            {
                try
                {
                    if (Directory.GetCreationTimeUtc(dir) < oldest)
                        Directory.Delete(dir, true);
                }
                catch (IOException)
                {
                    // in use
                }
                catch (UnauthorizedAccessException)
                {
                    // in use
                }
            }
        }

        /// <summary>
        /// Page handler of the Delete button: deletes the chosen shape and answers with the new map.
        /// </summary>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnPostDelete()
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(GISId, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new OkObjectResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                DeleteShp(v);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Page handler of the Cancel button: ends editing and clears the form.
        /// </summary>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnPostCancel()
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(GISId, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new OkObjectResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                Cancel(v);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Page handler of the "Edit mode" button: switches the map to edit mode.
        /// </summary>
        /// <param name="id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetEdit(string id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new OkObjectResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                v.Mode = TatukGIS.NDK.ASPNET.Components.TGIS_ViewerMode.Edit;
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Finds the shape under the click, sends its fields to the form and, in edit mode, starts editing it; a click
        /// without a shape empties the form and sets the Select mode.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click</param>
        private void GIS_Click(object sender, ImageClickEventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            TGIS_LayerVector ll = (TGIS_LayerVector)GIS.Get(EDIT_LAYER);

            TGIS_Shape shp = ll.Locate(GIS.ScreenToMap(new Point(e.X, e.Y)), 10 / GIS.Zoom);

            if (shp != null)
            {
                GIS.SetParameters("UserBool", BoolText(shp.GetField("eYesNo")));
                GIS.SetParameters("UserCaption", Convert.ToString(shp.GetField("Caption")));
                GIS.SetParameters("UserText", Convert.ToString(shp.GetField("eText")));
                // invariant numbers: the number inputs of the page read them in any language of the server
                GIS.SetParameters("UserInt", Convert.ToString(shp.GetField("eInt"), CultureInfo.InvariantCulture));
                GIS.SetParameters("UserFloat", Convert.ToString(shp.GetField("eFloat"), CultureInfo.InvariantCulture));
                GIS.SetParameters("UserNumber", Convert.ToString(shp.GetField("eDecimal"), CultureInfo.InvariantCulture));
                GIS.SetParameters("UserDate", DateText(shp.GetField("eData")));

                if (GIS.Mode == TatukGIS.NDK.ASPNET.Components.TGIS_ViewerMode.Edit) {
                    GIS.EditShape(shp);
                }
            }
            else
            {
                GIS.Mode = TatukGIS.NDK.ASPNET.Components.TGIS_ViewerMode.Select;
                GIS.SetParameters("UserBool", bool.TrueString);
                GIS.SetParameters("UserCaption", string.Empty);
                GIS.SetParameters("UserText", string.Empty);
                GIS.SetParameters("UserInt", string.Empty);
                GIS.SetParameters("UserFloat", string.Empty);
                GIS.SetParameters("UserNumber", string.Empty);
                GIS.SetParameters("UserDate", string.Empty);
            }
        }

        /// <summary>
        /// The value of the yes/no field as True or False (the form binds these). The native SQLite layer (Windows)
        /// gives a boolean; through ADO.NET (Microsoft.Data.Sqlite on Linux and macOS) it is the stored number.
        /// </summary>
        private static string BoolText(object value)
        {
            if (value is bool flag)
                return flag.ToString();
            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (bool.TryParse(text, out bool parsed))
                return parsed.ToString();
            return (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number) && (number != 0)).ToString();
        }

        /// <summary>
        /// The value of the date field as yyyy-MM-dd. The native SQLite layer (Windows) gives a date;
        /// through ADO.NET (Microsoft.Data.Sqlite on Linux and macOS) the column is the stored text.
        /// </summary>
        private static string DateText(object value)
        {
            if (value is DateTime date)
                return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (DateTime.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                                  DateTimeStyles.None, out DateTime parsed))
                return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return string.Empty;
        }

        /// <summary>
        /// Empties the values of the form (yes, today, zeros).
        /// </summary>
        private void ClearFields()
        {
            UserCaption = string.Empty;
            UserText = string.Empty;
            UserBool = true;
            UserFloat = 0;
            UserInt = 0;
            UserDate = DateTime.Now;
            UserNumber = 0;
        }

        /// <summary>
        /// Name of the layer the sample edits.
        /// </summary>
        private const string EDIT_LAYER = "LayerEdit";

        /// <summary>
        /// Saves a shape edited in the browser. Save on the page sends it with GIS.CommitEdit("LayerEdit", values of
        /// the form) to api/tatukgis/commit, which raises this event while it holds the viewer. The geometry goes
        /// into the layer (Write), the fields get the values of the form, and the layer is saved. When a value is
        /// not valid, nothing is written and the page gets an error (409).
        /// </summary>
        /// <param name="_sender">the viewer</param>
        /// <param name="_e">the edited shape and the values of the form</param>
        private static void GIS_EditCommit(object _sender, TGIS_EditCommitEventArgs _e)
        {
            if ((_e.Layer != EDIT_LAYER) || (_e.Data.ValueKind != JsonValueKind.Object))
                return; // only the layer of the sample, with the values of the form

            JsonElement data = _e.Data;
            if (!long.TryParse(textOf(data, "int"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long valInt) ||
                !double.TryParse(textOf(data, "float"), NumberStyles.Float, CultureInfo.InvariantCulture, out double valFloat) ||
                !double.TryParse(textOf(data, "number"), NumberStyles.Float, CultureInfo.InvariantCulture, out double valNumber) ||
                !DateTime.TryParseExact(textOf(data, "date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime valDate))
                return; // not saved
            bool valBool = data.TryGetProperty("bool", out JsonElement b) && (b.ValueKind == JsonValueKind.True);

            TGIS_ViewerWeb gis = (TGIS_ViewerWeb)_sender;
            TGIS_LayerVector ll = (TGIS_LayerVector)gis.Get(EDIT_LAYER);
            TGIS_Shape shp = _e.Write(); // the geometry: the edited shape, or a new one

            if (ll.FieldInfo(ll.FindField("eYesNo")).FieldType == TGIS_FieldType.Boolean)
                shp.SetField("eYesNo", valBool);
            else // a number column (ADO.NET): 1 or 0, as stored
                shp.SetField("eYesNo", valBool ? 1 : 0);
            shp.SetField("Caption", textOf(data, "caption"));
            shp.SetField("eText", textOf(data, "text"));
            shp.SetField("eInt", valInt);
            shp.SetField("eFloat", valFloat);
            shp.SetField("eDecimal", valNumber);
            if (ll.FieldInfo(ll.FindField("eData")).FieldType == TGIS_FieldType.Date)
                shp.SetField("eData", valDate);
            else // a text column (ADO.NET): keep the ISO form of the stored dates
                shp.SetField("eData", valDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            ll.SaveData();
            gis.EndEdit(); // the server no longer sends the shape of its own edit (a click in the edit mode) to the page
            gis.Update();
        }

        /// <summary>
        /// A text value of the form data sent with the edit.
        /// </summary>
        /// <param name="_data">the form data: a JSON object</param>
        /// <param name="_name">name of the value</param>
        /// <returns>the text; empty when it is missing or not a text</returns>
        private static string textOf(JsonElement _data, string _name)
        {
            return _data.TryGetProperty(_name, out JsonElement v) && (v.ValueKind == JsonValueKind.String) ? v.GetString() : "";
        }

        /// <summary>
        /// Ends editing, sets the map mode back to Auto and clears the form.
        /// </summary>
        /// <param name="sender">the viewer</param>
        public void Cancel(object sender)
        {
            TGIS_ViewerWeb gis = (TGIS_ViewerWeb)sender;

            if (ShapeUid > 0)
            {
                ShapeUid = 0;
                gis.EndEdit();
            }
            else
                gis.EndEdit();

            gis.Mode = TatukGIS.NDK.ASPNET.Components.TGIS_ViewerMode.Auto;

            ClearFields();
            ShapeWkt = string.Empty;
            ShapeUid = 0;
            gis.SetParameters("ShapeWkt", ShapeWkt);
            gis.SetParameters("ShapeUid", "0");
        }

        /// <summary>
        /// Deletes the chosen shape from the layer and saves the layer, then clears the form.
        /// </summary>
        /// <param name="sender">the viewer</param>
        public void DeleteShp(object sender)
        {
            TGIS_ViewerWeb gis = (TGIS_ViewerWeb)sender;
            TGIS_LayerVector ll = (TGIS_LayerVector)gis.Get(EDIT_LAYER);

            if (ShapeUid > 0)
            {
                TGIS_Shape shp = ll.GetShape(ShapeUid);
                if (shp != null)
                {
                    shp.MakeEditable().Delete();
                    ll.SaveData();
                }
                ShapeUid = 0;

                gis.EndEdit();
                gis.Update();
            }
            else
                gis.EndEdit();

            ClearFields();
            ShapeWkt = string.Empty;
            gis.SetParameters("ShapeWkt", ShapeWkt);
            gis.SetParameters("ShapeUid", "0");
        }
    }
}
