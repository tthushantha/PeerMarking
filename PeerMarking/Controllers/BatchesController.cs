using CsvHelper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PeerMarking.DTOs;
using PeerMarking.Models;
using System.Globalization;
using CsvHelper;
using System.Globalization;

namespace PeerMarking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class BatchesController : Controller
    {
        private readonly PeerMarkingDbContext _context;
        private readonly IConfiguration _configuration;

        public BatchesController(PeerMarkingDbContext context,
            IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // GET: /api/batches/{id}/students -> Get all students in a specific batch
        [HttpGet("{id}/students")]
        public async Task<ActionResult<IEnumerable<Student>>> GetStudentsByBatch(int id)
        {
            // check if the batch exists
            var batchExists = await _context.Batches.AnyAsync(b => b.BatchId == id);
            if (!batchExists)
            {
                return NotFound(new { message = $"Batch {id} not found" });
            }

            // Get all students belonging to that batch
            var students = await _context.Students
                .Where(s => s.BatchId == id)
                .OrderBy(s => s.LastName)
                .ToListAsync();

            return Ok(students);
        }

        // GET: /api/batches -> Get all batches
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Batch>>> GetBatches()
        {
            var batches = await _context.Batches.ToListAsync();
            return Ok(batches);


        }

        // GET: /api/batches/{id} -> Update batch name
        [HttpGet("{id}")]
        public async Task<ActionResult<Batch>> GetBatch(int id)
        {
            var batch = await _context.Batches.FindAsync(id);
            if (batch == null)
                return NotFound(new { message = $"Batch {id} not found" });

            return Ok(batch);
        }

        // POST: /api/batches -> Create a new batch
        [HttpPost]
        public async Task<ActionResult<Batch>> CreateBatch([FromBody] CreateBatchDto request)
        {
            // Validate request
            if (string.IsNullOrWhiteSpace(request.BatchName))
            {
                return BadRequest(new { message = "BatchName is required" });
            }

            // Check for duplicate batch name
            var exists = await _context.Batches
                .AnyAsync(b => b.BatchName == request.BatchName);

            if (exists)
            {
                return Conflict(new { message = $"Batch '{request.BatchName}' already exists" });
            }

            // Create new batch
            var batch = new Batch
            {
                BatchName = request.BatchName,
                TotalStudents = 0,
                CreatedAt = DateTime.UtcNow
            };

            _context.Batches.Add(batch);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetBatch),           // links to GET /api/batches/{id}
                new { id = batch.BatchId },
                new
                {
                    batchId = batch.BatchId,
                    batchName = batch.BatchName,
                    createdAt = batch.CreatedAt
                }
            );
        }

        // PUT: /api/batches/{id} -> Update an existing batch (only name can be updated)
        [HttpPut("{id}")]
        public async Task<ActionResult> UpdateBatch(int id, [FromBody] CreateBatchDto request)
        {
            // ── 1. Check batch exists ─────────────────────────────────────────
            var batch = await _context.Batches.FindAsync(id);
            if (batch == null)
                return NotFound(new { message = $"Batch {id} not found" });

            // ── 2. Validate ───────────────────────────────────────────────────
            if (string.IsNullOrWhiteSpace(request.BatchName))
                return BadRequest(new { message = "BatchName is required" });

            // ── 3. Check duplicate name (exclude current batch) ───────────────
            var exists = await _context.Batches
                .AnyAsync(b => b.BatchName == request.BatchName
                            && b.BatchId != id);
            if (exists)
                return Conflict(new { message = $"Batch name '{request.BatchName}' already exists" });

            // ── 4. Update and save ────────────────────────────────────────────
            batch.BatchName = request.BatchName;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                batchId = batch.BatchId,
                batchName = batch.BatchName
            });
        }


        // DELETE: /api/batches/{id} -> Delete a batch and all its students
        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteBatch(int id)
        {
            // ── 1. Check batch exists ─────────────────────────────────────────
            var batch = await _context.Batches.FindAsync(id);
            if (batch == null)
                return NotFound(new { message = $"Batch {id} not found" });

            // ── 2. Check if batch has active sessions ─────────────────────────
            var hasSession = await _context.PresentationSessions
                .AnyAsync(s => s.BatchId == id);
            if (hasSession)
                return Conflict(new
                {
                    message = "Cannot delete batch — it has existing presentation sessions"
                });

            // ── 3. Delete batch (students cascade automatically) ──────────────
            _context.Batches.Remove(batch);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = $"Batch {id} and all its students deleted successfully"
            });
        }

        // POST: /api/batches/{id}/import -> Import students from a CSV file into a specific batch
        [HttpPost("{id}/import")]
        public async Task<ActionResult> ImportStudents(int id, IFormFile file)
        {
            // ── 1. Check batch exists ─────────────────────────────────────────
            var batch = await _context.Batches.FindAsync(id);
            if (batch == null)
                return NotFound(new { message = $"Batch {id} not found" });

            // ── 2. Validate file ──────────────────────────────────────────────
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "Please upload a CSV file" });

            if (!file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "File must be a .csv file" });

            // ── 3. Define save location ───────────────────────────────────────
            // Read path from config
            var basePath = _configuration["FileStorage:UploadsPath"] ?? "Uploads";
            var uploadsFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                basePath, "batches"
            );

            // Create folder if it doesn't exist
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            // Give file a unique name 
            var fileName = $"batch_{id}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
            var filePath = Path.Combine(uploadsFolder, fileName);

            // ── 4. Save file to disk ──────────────────────────────────────────
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // ── 5. Read CSV from saved file path ──────────────────────────────
            var imported = 0;
            var skipped = 0;
            var errors = new List<object>();

            using var reader = new StreamReader(filePath);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);

            await csv.ReadAsync();
            csv.ReadHeader();

            var row = 1;

            while (await csv.ReadAsync())
            {
                row++;
                try
                {
                    var studentIdStr = csv.GetField("StudentID")?.Trim();
                    var firstName = csv.GetField("FirstName")?.Trim();
                    var lastName = csv.GetField("LastName")?.Trim();
                    var email = csv.GetField("Email")?.Trim();

                    // ── 6. Validate fields ────────────────────────────────────
                    if (string.IsNullOrEmpty(studentIdStr) ||
                        string.IsNullOrEmpty(firstName) ||
                        string.IsNullOrEmpty(lastName) ||
                        string.IsNullOrEmpty(email))
                    {
                        errors.Add(new { row, reason = "Missing required fields" });
                        skipped++;
                        continue;
                    }

                    if (!int.TryParse(studentIdStr, out int studentId))
                    {
                        errors.Add(new { row, reason = $"Invalid StudentID: {studentIdStr}" });
                        skipped++;
                        continue;
                    }

                    // ── 7. Check duplicates ───────────────────────────────────
                    var studentExists = await _context.Students
                        .AnyAsync(s => s.StudentId == studentId);
                    if (studentExists)
                    {
                        errors.Add(new { row, reason = $"StudentID {studentId} already exists" });
                        skipped++;
                        continue;
                    }

                    var emailExists = await _context.Students
                        .AnyAsync(s => s.Email == email);
                    if (emailExists)
                    {
                        errors.Add(new { row, reason = $"Email {email} already in use" });
                        skipped++;
                        continue;
                    }

                    // ── 8. Add to context ─────────────────────────────────────
                    _context.Students.Add(new Student
                    {
                        StudentId = studentId,
                        FirstName = firstName,
                        LastName = lastName,
                        Email = email,
                        BatchId = id,
                        ImportedAt = DateTime.UtcNow
                    });

                    imported++;
                }
                catch (Exception ex)
                {
                    errors.Add(new { row, reason = $"Unexpected error: {ex.Message}" });
                    skipped++;
                }
            }

            // ── 9. Save students to DB ────────────────────────────────────────
            if (imported > 0)
            {
                await _context.SaveChangesAsync();

                batch.TotalStudents = await _context.Students
                    .CountAsync(s => s.BatchId == id);
                await _context.SaveChangesAsync();
            }

            // ── 10. Return summary with saved file path ───────────────────────
            return Ok(new
            {
                batchId = id,
                imported,
                skipped,
                errors,
                savedFile = fileName 
            });
        }

    }
}