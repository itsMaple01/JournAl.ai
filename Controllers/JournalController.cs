using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JournAl.ai.Data;
using JournAl.ai.Models;
using JournAl.ai.Services;

namespace JournAl.ai.Controllers
{
    public class JournalController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly GroqService _groqService;

        public JournalController(ApplicationDbContext context, GroqService groqService)
        {
            _context = context;
            _groqService = groqService;
        }

        public IActionResult Index()
        {
            // Check if user is logged in
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var userName = HttpContext.Session.GetString("UserName");
            ViewBag.UserName = userName;
            return View();
        }

        // NEW: Trash/Recently Deleted view
        public IActionResult Trash()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var userName = HttpContext.Session.GetString("UserName");
            ViewBag.UserName = userName;
            return View();
        }

        // READ - Get all journals (NOT deleted) - NOW INCLUDES AI INSIGHT
        [HttpGet]
        public async Task<IActionResult> GetJournals()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var journals = await _context.Database
                    .SqlQueryRaw<JournalDto>(@"
                        SELECT JournalId, Title, Content, AiInsight, CreatedAt 
                        FROM Journals 
                        WHERE UserId = {0} AND IsDeleted = 0
                        ORDER BY CreatedAt DESC", userId)
                    .ToListAsync();

                return Json(journals);
            }
            catch
            {
                return Json(new List<JournalDto>());
            }
        }

        // NEW: Get deleted journals (Recently Deleted)
        [HttpGet]
        public async Task<IActionResult> GetDeletedJournals()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var journals = await _context.Journals
                    .Where(j => j.UserId == userId && j.IsDeleted == true && j.DeletedAt != null)
                    .OrderByDescending(j => j.DeletedAt)
                    .Select(j => new DeletedJournalDto
                    {
                        JournalId = j.JournalId,
                        Title = j.Title,
                        Content = j.Content,
                        DeletedAt = j.DeletedAt!.Value,
                        DaysUntilDeletion = 30 - EF.Functions.DateDiffDay(j.DeletedAt!.Value, DateTime.UtcNow)
                    })
                    .ToListAsync();

                return Json(journals);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                return Json(new List<DeletedJournalDto>());
            }
        }

        // READ - Get single journal - NOW INCLUDES AI INSIGHT
        [HttpGet]
        public async Task<IActionResult> GetJournal(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var journal = await _context.Database
                    .SqlQueryRaw<JournalDto>(@"
                        SELECT JournalId, Title, Content, AiInsight, CreatedAt 
                        FROM Journals 
                        WHERE JournalId = {0} AND UserId = {1} AND IsDeleted = 0", id, userId)
                    .FirstOrDefaultAsync();

                if (journal == null)
                {
                    return NotFound();
                }

                return Json(journal);
            }
            catch
            {
                return StatusCode(500, new { success = false, message = "Failed to retrieve journal" });
            }
        }

        // CREATE - Save journal only (no AI insight)
        [HttpPost]
        public async Task<IActionResult> SaveJournal([FromBody] JournalRequest request)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                await _context.Database.ExecuteSqlRawAsync(@"
                    INSERT INTO Journals (UserId, Title, Content, CreatedAt, IsDeleted)
                    VALUES ({0}, {1}, {2}, {3}, 0)",
                    userId, request.Title, request.Content, DateTime.UtcNow);

                return Ok(new { success = true, message = "Journal saved successfully" });
            }
            catch
            {
                return StatusCode(500, new { success = false, message = "Failed to save journal" });
            }
        }

        // CREATE - Save journal WITH AI insight (UPDATED)
        [HttpPost]
        public async Task<IActionResult> SaveWithInsight([FromBody] JournalRequest request)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                // Get AI insight using Groq API
                var insight = await _groqService.GetTherapeuticInsight(request.Content);

                // Save the journal entry WITH the AI insight
                await _context.Database.ExecuteSqlRawAsync(@"
                    INSERT INTO Journals (UserId, Title, Content, AiInsight, CreatedAt, IsDeleted)
                    VALUES ({0}, {1}, {2}, {3}, {4}, 0)",
                    userId, request.Title, request.Content, insight, DateTime.UtcNow);

                return Ok(new
                {
                    success = true,
                    message = "Journal saved successfully",
                    insight = insight
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in SaveWithInsight: {ex.Message}");
                return StatusCode(500, new
                {
                    success = false,
                    message = "Failed to save journal or get insight",
                    insight = "I'm having trouble connecting right now, but your thoughts are safely saved. Please try again in a moment."
                });
            }
        }

        // GET AI insight without saving (for follow-up questions)
        [HttpPost]
        public async Task<IActionResult> GetInsight([FromBody] InsightRequest request)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var insight = await _groqService.GetTherapeuticInsight(
                    request.Content,
                    request.ConversationHistory
                );

                return Ok(new
                {
                    success = true,
                    insight = insight
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetInsight: {ex.Message}");
                return StatusCode(500, new
                {
                    success = false,
                    message = "Failed to get insight",
                    insight = "I'm experiencing some technical difficulties. Please try again in a moment."
                });
            }
        }

        // UPDATE - Update journal
        [HttpPut]
        public async Task<IActionResult> UpdateJournal(int id, [FromBody] JournalRequest request)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var rowsAffected = await _context.Database.ExecuteSqlRawAsync(@"
                    UPDATE Journals 
                    SET Title = {0}, Content = {1}, UpdatedAt = {2}
                    WHERE JournalId = {3} AND UserId = {4} AND IsDeleted = 0",
                    request.Title, request.Content, DateTime.UtcNow, id, userId);

                if (rowsAffected == 0)
                {
                    return NotFound(new { success = false, message = "Journal not found" });
                }

                return Ok(new { success = true, message = "Journal updated successfully" });
            }
            catch
            {
                return StatusCode(500, new { success = false, message = "Failed to update journal" });
            }
        }

        // SOFT DELETE - Move to Recently Deleted
        [HttpDelete]
        public async Task<IActionResult> DeleteJournal(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var rowsAffected = await _context.Database.ExecuteSqlRawAsync(@"
                    UPDATE Journals 
                    SET IsDeleted = 1, DeletedAt = {0}
                    WHERE JournalId = {1} AND UserId = {2}",
                    DateTime.UtcNow, id, userId);

                if (rowsAffected == 0)
                {
                    return NotFound(new { success = false, message = "Journal not found" });
                }

                return Ok(new { success = true, message = "Journal moved to Recently Deleted" });
            }
            catch
            {
                return StatusCode(500, new { success = false, message = "Failed to delete journal" });
            }
        }

        // NEW: Recover from Recently Deleted
        [HttpPost]
        public async Task<IActionResult> RecoverJournal(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var rowsAffected = await _context.Database.ExecuteSqlRawAsync(@"
                    UPDATE Journals 
                    SET IsDeleted = 0, DeletedAt = NULL
                    WHERE JournalId = {0} AND UserId = {1} AND IsDeleted = 1",
                    id, userId);

                if (rowsAffected == 0)
                {
                    return NotFound(new { success = false, message = "Journal not found in trash" });
                }

                return Ok(new { success = true, message = "Journal recovered successfully" });
            }
            catch
            {
                return StatusCode(500, new { success = false, message = "Failed to recover journal" });
            }
        }

        // NEW: Delete permanently
        [HttpDelete]
        public async Task<IActionResult> DeletePermanently(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var rowsAffected = await _context.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM Journals 
                    WHERE JournalId = {0} AND UserId = {1} AND IsDeleted = 1",
                    id, userId);

                if (rowsAffected == 0)
                {
                    return NotFound(new { success = false, message = "Journal not found in trash" });
                }

                return Ok(new { success = true, message = "Journal permanently deleted" });
            }
            catch
            {
                return StatusCode(500, new { success = false, message = "Failed to delete journal" });
            }
        }

        // NEW: Delete all from trash permanently
        [HttpDelete]
        public async Task<IActionResult> DeleteAllPermanently()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var rowsAffected = await _context.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM Journals 
                    WHERE UserId = {0} AND IsDeleted = 1",
                    userId);

                return Ok(new { success = true, count = rowsAffected, message = $"{rowsAffected} journal(s) permanently deleted" });
            }
            catch
            {
                return StatusCode(500, new { success = false, message = "Failed to delete journals" });
            }
        }
    }

    // DTOs for journal operations
    public class JournalDto
    {
        public int JournalId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string? AiInsight { get; set; }  // NEW: AI insight field
        public DateTime CreatedAt { get; set; }
    }

    public class DeletedJournalDto
    {
        public int JournalId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public DateTime DeletedAt { get; set; }
        public int DaysUntilDeletion { get; set; }
    }

    public class JournalRequest
    {
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }

    public class InsightRequest
    {
        public string Content { get; set; } = string.Empty;
        public string? ConversationHistory { get; set; }
    }
}