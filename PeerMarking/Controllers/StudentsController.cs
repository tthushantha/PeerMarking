using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PeerMarking.DTOs;
using PeerMarking.Models;

namespace PeerMarking.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StudentsController : ControllerBase
    {
        //private readonly ILogger<StudentController> _logger;
        private readonly PeerMarkingDbContext _context;

        public StudentsController(PeerMarkingDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<List<Student>>> GetStudents()
        {
            return Ok(await _context.Students.ToListAsync());

        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Student>> GetStudent(int id)
        {
            var student = await _context.Students.FindAsync(id);
            if (student == null)
            {
                return NotFound();
            }
            return Ok(student);
        }

        // PUT: /api/students/{id} -> Update an existing student (partial updates allowed)
        [HttpPut("{id}")]
        public async Task<ActionResult> UpdateStudent(int id, [FromBody] UpdateStudentDto request)
        {
            // ── 1. Check student exists ───────────────────────────────────────
            var student = await _context.Students.FindAsync(id);
            if (student == null)
                return NotFound(new { message = $"Student {id} not found" });

            // ── 2. Check duplicate email (exclude current student) ────────────
            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                var emailExists = await _context.Students
                    .AnyAsync(s => s.Email == request.Email
                                && s.StudentId != id);
                if (emailExists)
                    return Conflict(new { message = $"Email '{request.Email}' already in use" });
            }

            // ── 3. Apply updates (only update fields that are provided) ────────
            if (!string.IsNullOrWhiteSpace(request.FirstName))
                student.FirstName = request.FirstName;

            if (!string.IsNullOrWhiteSpace(request.LastName))
                student.LastName = request.LastName;

            if (!string.IsNullOrWhiteSpace(request.Email))
                student.Email = request.Email;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                studentId = student.StudentId,
                firstName = student.FirstName,
                lastName = student.LastName,
                email = student.Email,
                batchId = student.BatchId
            });
        }


        // DELETE: /api/students/{id} -> Delete a student (only if not assigned as a marker in any session)
        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteStudent(int id)
        {
            // ── 1. Check student exists ───────────────────────────────────────
            var student = await _context.Students.FindAsync(id);
            if (student == null)
                return NotFound(new { message = $"Student {id} not found" });

            // ── 2. Check if student is a selected marker in any session ────────
            var isMarker = await _context.SelectedMarkers
                .AnyAsync(m => m.StudentId == id);
            if (isMarker)
                return Conflict(new
                {
                    message = "Cannot delete student — they are assigned as a marker in a session"
                });

            // ── 3. Delete student and update batch TotalStudents ──────────────
            var batchId = student.BatchId;
            _context.Students.Remove(student);
            await _context.SaveChangesAsync();

            // Update TotalStudents count on the batch
            var batch = await _context.Batches.FindAsync(batchId);
            if (batch != null)
            {
                batch.TotalStudents = await _context.Students
                    .CountAsync(s => s.BatchId == batchId);
                await _context.SaveChangesAsync();
            }

            return Ok(new { message = $"Student {id} deleted successfully" });
        }

    }
}
