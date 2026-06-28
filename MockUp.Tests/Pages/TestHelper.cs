using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using MockUp.Services;
using Moq;

namespace MockUp.Tests.Pages
{
    /// <summary>
    /// Helper class to configure context and services for Razor Page unit tests.
    /// Provides shared mock objects, contexts, and service instances so each
    /// individual test class doesn't need to set them up independently.
    /// </summary>
    public static class TestHelper
    {
        // Mock web host environment to fake the wwwroot path during testing
        public static Mock<IWebHostEnvironment> MockWebHostEnvironment;

        // Default HTTP context used by Razor pages during testing
        public static DefaultHttpContext HttpContextDefault;

        // ModelStateDictionary holds form validation state
        public static ModelStateDictionary ModelState;

        // ActionContext represents the context for an action method execution
        public static ActionContext ActionContext;

        // Provides metadata about model types
        public static EmptyModelMetadataProvider ModelMetadataProvider;

        // Stores view-related data passed between page and view
        public static ViewDataDictionary ViewData;

        // Stores temporary data across redirects
        public static TempDataDictionary TempData;

        // PageContext required by Razor PageModels during testing
        public static PageContext PageContext;

        // Subscription tier service for tests that need it
        public static JsonFileSubscriptionTierService TierService;

        /// <summary>
        /// Static constructor runs once when the class is first accessed.
        /// Initializes all shared test helpers in the correct order.
        /// </summary>
        static TestHelper()
        {
            // Set up mock IWebHostEnvironment pointing to test wwwroot
            MockWebHostEnvironment = new Mock<IWebHostEnvironment>();
            MockWebHostEnvironment.Setup(m => m.EnvironmentName).Returns("Hosting:UnitTestEnvironment");
            MockWebHostEnvironment.Setup(m => m.WebRootPath).Returns(TestFixture.DataWebRootPath);
            MockWebHostEnvironment.Setup(m => m.ContentRootPath).Returns(TestFixture.DataContentRootPath);

            // Build a fake HTTP context with a trace identifier for testing
            HttpContextDefault = new DefaultHttpContext
            {
                TraceIdentifier = "trace"
            };

            // ModelState tracks validation state of form fields
            ModelState = new ModelStateDictionary();
            ActionContext = new ActionContext(
                HttpContextDefault,
                HttpContextDefault.GetRouteData(),
                new PageActionDescriptor(),
                ModelState);

            // ViewData and TempData provide page-level state during tests
            ModelMetadataProvider = new EmptyModelMetadataProvider();
            ViewData = new ViewDataDictionary(ModelMetadataProvider, ModelState);
            TempData = new TempDataDictionary(HttpContextDefault, Mock.Of<ITempDataProvider>());

            // Build the PageContext that Razor pages need during testing
            PageContext = new PageContext(ActionContext)
            {
                ViewData = ViewData,
                HttpContext = HttpContextDefault
            };

            // Initialize the JSON file service using the mocked web host
            TierService = new JsonFileSubscriptionTierService(MockWebHostEnvironment.Object);
        }
    }
}