using TatukGIS.NDK;

namespace SamplesBlazor
{
    /// <summary>
    /// The sample data (the Poland project, as in the Samples application): a package downloaded from the TatukGIS
    /// server at the first start of the application and copied to App_Data, where the pages open it.
    /// </summary>
    public static class SampleData
    {
        /// <summary>
        /// The package of the sample data: name and version.
        /// </summary>
        private const string Package = "ASPNET-Blazor.1";

        /// <summary>
        /// The folder of the sample data.
        /// </summary>
        public static string Root { get; private set; }

        /// <summary>
        /// The project of Poland.
        /// </summary>
        public static string Poland => Path.Combine(Root, "Poland", "DCW", "poland.ttkproject");

        /// <summary>
        /// Downloads the package of the sample data, if it is not on this computer yet, and copies the files that
        /// App_Data does not have. Files that are in App_Data are never overwritten. Call it before the
        /// application starts.
        /// </summary>
        /// <param name="_contentRoot">content root of the application</param>
        /// <param name="_logger">log of the application</param>
        /// <exception cref="InvalidOperationException">
        /// The data cannot be downloaded or copied, and App_Data does not have it.
        /// </exception>
        public static void Init(string _contentRoot, ILogger _logger)
        {
            Root = Path.Combine(_contentRoot, "App_Data");
            string folder = Path.GetDirectoryName(Poland);
            try
            {
                _logger.LogInformation("Preparing the sample data {Package} (downloaded at the first start)...", Package);
                // the folder of the sample data on this computer, common to all packages (Windows:
                // C:\Users\Public\Documents\TatukGIS\Data): this package has the folder DCW
                string data = TGIS_Utils.GisSamplesDataDirDownload(Package);
                int count = copyMissing(Path.Combine(data, "DCW"), folder);
                _logger.LogInformation("Sample data: {Count} files copied from {Source} to {Target}", count, data, folder);
            }
            catch (Exception ex) when (File.Exists(Poland))
            {
                // no network, or no access to the folder of the sample data: App_Data has the data already
                _logger.LogWarning(ex, "The sample data {Package} was not checked, App_Data is used as it is", Package);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"The sample data {Package} cannot be downloaded or copied to {folder}: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Copies the files of a folder and of its subfolders that the target folder does not have.
        /// </summary>
        /// <param name="_source">folder to copy</param>
        /// <param name="_target">target folder, created when it does not exist</param>
        /// <returns>number of the copied files</returns>
        private static int copyMissing(string _source, string _target)
        {
            int count = 0;
            string[] files = Directory.GetFiles(_source); // before the target is created: the source may not exist
            Directory.CreateDirectory(_target);
            foreach (string file in files)
            {
                string target = Path.Combine(_target, Path.GetFileName(file));
                if (File.Exists(target))
                    continue;
                File.Copy(file, target);
                count++;
            }
            foreach (string dir in Directory.GetDirectories(_source))
                count += copyMissing(dir, Path.Combine(_target, Path.GetFileName(dir)));
            return count;
        }
    }
}
