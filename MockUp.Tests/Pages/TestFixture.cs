using System.IO;
using NUnit.Framework;

namespace MockUp.Tests.Pages
{
    /// <summary>
    /// TestFixture is a necessary class for starting up unit tests.
    /// Copies test data files to the unit test working directory so 
    /// services can read them during testing.
    /// </summary>
    [SetUpFixture]
    public class TestFixture
    {
        // Path to the Web Root used during testing
        public static string DataWebRootPath = "./wwwroot";

        // Path to the data folder for content
        public static string DataContentRootPath = "./";

        /// <summary>
        /// Runs once before all tests in the project.
        /// Copies the data files from MockUp project's wwwroot/data folder
        /// into the test project's working directory so JsonFile services can find them.
        /// </summary>
        [OneTimeSetUp]
        public void RunBeforeAnyTests()
        {
            // Source path - MockUp project's data folder
            var DataWebPath = "../../../../MockUp/wwwroot/data";

            // Destination path - inside the test project working directory
            var DataUTDirectory = "wwwroot";
            var DataUTPath = DataUTDirectory + "/data";

            // Delete and recreate the destination folder for clean state
            if (Directory.Exists(DataUTDirectory))
            {
                Directory.Delete(DataUTDirectory, true);
            }
            Directory.CreateDirectory(DataUTPath);

            // Copy each JSON file from source to destination
            var filePaths = Directory.GetFiles(DataWebPath);
            foreach (var filename in filePaths)
            {
                var originalFilePathName = filename.ToString();
                var newFilePathName = originalFilePathName.Replace(DataWebPath, DataUTPath);
                File.Copy(originalFilePathName, newFilePathName);
            }
        }

        /// <summary>
        /// Runs once after all tests complete.
        /// Used for any cleanup activities.
        /// </summary>
        [OneTimeTearDown]
        public void RunAfterAnyTests()
        {
        }
    }
}