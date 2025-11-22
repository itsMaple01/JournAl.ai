using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JournAl.ai.Pages
{
    public class IndexModel : PageModel
    {
        private readonly ILogger<IndexModel> _logger;

        public IndexModel(ILogger<IndexModel> logger)
        {
            _logger = logger;
        }

        public void OnGet()
        {
            // Check if user is logged in
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                Response.Redirect("/Auth/Login");
                return;
            }

            // Get user info from session
            var userName = HttpContext.Session.GetString("UserName");
            ViewData["UserName"] = userName;

            _logger.LogInformation("JournAl.ai chat page loaded for user: {UserName}", userName);
        }
    }
}