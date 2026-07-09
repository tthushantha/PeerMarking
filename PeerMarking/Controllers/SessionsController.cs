using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PeerMarking.DTOs;
using PeerMarking.Models;
using System.Security.Claims;
using System.Security.Cryptography;

namespace PeerMarking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class SessionsController : ControllerBase
    {
        private readonly PeerMarkingDbContext _context;

        public SessionsController(PeerMarkingDbContext context)
        {
            _context = context;
        }

        // ── Helper: get current lecturer ID from JWT ──────────────────────
        private int? GetCurrentLecturerId()
        {
            var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idStr, out int id) ? id : null;
        }

        // ── Helper: random marker selection logic ─────────────────────────
        // Picks 3 markers if batch < 20 students, 4 if >= 20
        private async Task<List<Student>> SelectRandomMarkers(int batchId, int markerCount)
        {
            var students = await _context.Students
                .Where(s => s.BatchId == batchId)
                .ToListAsync();

            // Shuffle using Fisher-Yates algorithm
            var rng = new Random();
            for (int i = students.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (students[i], students[j]) = (students[j], students[i]);
            }

            return students.Take(markerCount).ToList();
        }

        // ── Helper: generate unique temp credentials ──────────────────────
        private (string username, string password) GenerateTempCredentials()
        {
            // Username: mrk_ + 8 random alphanumeric chars
            var username = $"mrk_{GenerateRandomString(8)}";

            // Password: 4 chars + @ + 4 chars + ! + 2 digits
            // e.g. Xk9p@mR3!47
            var password = $"{GenerateRandomString(4)}@{GenerateRandomString(4)}!{RandomNumberGenerator.GetInt32(10, 99)}";

            return (username, password);
        }

        private string GenerateRandomString(int length)
        {
            // Mix of uppercase, lowercase, numbers — easy to read, hard to guess
            const string chars = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";

            return new string(Enumerable.Range(0, length)
                .Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)])
                .ToArray());
        }

        // ─────────────────────────────────────────────────────────────────
        // GET /api/sessions
        // List all presentation sessions
        // ─────────────────────────────────────────────────────────────────
        [HttpGet]
        public async Task<ActionResult> GetAllSessions()
        {
            var sessions = await _context.PresentationSessions
                .Include(s => s.Batch)
                .Include(s => s.Rubric)
                .Include(s => s.Lecturer)
                .Include(s => s.SelectedMarkers)
                .OrderByDescending(s => s.SessionDate)
                .Select(s => new
                {
                    sessionId = s.SessionId,
                    sessionDate = s.SessionDate,
                    markerCount = s.MarkerCount,
                    batch = new
                    {
                        batchId = s.Batch.BatchId,
                        batchName = s.Batch.BatchName,
                        totalStudents = s.Batch.TotalStudents
                    },
                    rubric = new
                    {
                        rubricId = s.Rubric.RubricId,
                        rubricName = s.Rubric.RubricName
                    },
                    lecturer = new
                    {
                        lecturerId = s.Lecturer.LecturerId,
                        fullName = s.Lecturer.FirstName + " " + s.Lecturer.LastName
                    },
                    markersSelected = s.SelectedMarkers.Count,
                    marksSubmitted = s.Marks.Count
                })
                .ToListAsync();

            return Ok(sessions);
        }

        // ─────────────────────────────────────────────────────────────────
        // GET /api/sessions/{id}
        // Get full session details + markers
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("{id}")]
        public async Task<ActionResult> GetSession(int id)
        {
            var session = await _context.PresentationSessions
                .Include(s => s.Batch)
                    .ThenInclude(b => b.Students)
                .Include(s => s.Rubric)
                    .ThenInclude(r => r.RubricCriteria.OrderBy(c => c.SortOrder))
                .Include(s => s.Lecturer)
                .Include(s => s.SelectedMarkers)
                    .ThenInclude(m => m.Student)
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
                return NotFound(new { message = $"Session {id} not found" });

            return Ok(new
            {
                sessionId = session.SessionId,
                sessionDate = session.SessionDate,
                markerCount = session.MarkerCount,

                batch = new
                {
                    batchId = session.Batch.BatchId,
                    batchName = session.Batch.BatchName,
                    totalStudents = session.Batch.Students.Count
                },

                rubric = new
                {
                    rubricId = session.Rubric.RubricId,
                    rubricName = session.Rubric.RubricName,
                    criteria = session.Rubric.RubricCriteria.Select(c => new
                    {
                        criteriaId = c.CriteriaId,
                        criteriaName = c.CriteriaName,
                        maxScore = c.MaxScore,
                        description = c.Description,
                        sortOrder = c.SortOrder
                    })
                },

                lecturer = new
                {
                    lecturerId = session.Lecturer.LecturerId,
                    fullName = $"{session.Lecturer.FirstName} {session.Lecturer.LastName}",
                    email = session.Lecturer.Email
                },

                markers = session.SelectedMarkers.Select(m => new
                {
                    markerId = m.MarkerId,
                    studentId = m.StudentId,
                    studentName = $"{m.Student.FirstName} {m.Student.LastName}",
                    email = m.Student.Email,
                    tempUsername = m.TempUsername,
                    isUsed = m.IsUsed,
                    assignedAt = m.AssignedAt,
                    usedAt = m.UsedAt
                })
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // POST /api/sessions
        // Create session — auto triggers marker selection
        // ─────────────────────────────────────────────────────────────────
        [HttpPost]
        public async Task<ActionResult> CreateSession(
            [FromBody] CreateSessionDto request)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Validate required fields
            if (request.BatchId <= 0 ||
                request.RubricId <= 0 ||
                request.SessionDate == default)
                return BadRequest(new
                {
                    message = "BatchId, RubricId and SessionDate are required"
                });

            // 2. Check batch exists and has students
            var batch = await _context.Batches
                .Include(b => b.Students)
                .FirstOrDefaultAsync(b => b.BatchId == request.BatchId);

            if (batch == null)
                return NotFound(new { message = $"Batch {request.BatchId} not found" });

            if (!batch.Students.Any())
                return BadRequest(new
                {
                    message = "Cannot create session — batch has no students"
                });

            // 3. Check rubric exists
            var rubric = await _context.Rubrics
                .Include(r => r.RubricCriteria)
                .FirstOrDefaultAsync(r => r.RubricId == request.RubricId);

            if (rubric == null)
                return NotFound(new { message = $"Rubric {request.RubricId} not found" });

            if (!rubric.RubricCriteria.Any())
                return BadRequest(new
                {
                    message = "Cannot create session — rubric has no criteria"
                });

            // 4. Check session date is not in the past
            if (request.SessionDate < DateOnly.FromDateTime(DateTime.UtcNow))
                return BadRequest(new
                {
                    message = "Session date cannot be in the past"
                });

            // 5. Determine marker count — 3 if < 20 students, 4 if >= 20
            var totalStudents = batch.Students.Count;
            var markerCount = totalStudents >= 20 ? 4 : 3;

            // 6. Check enough students to pick markers
            if (totalStudents < markerCount)
                return BadRequest(new
                {
                    message = $"Not enough students in batch to select {markerCount} markers",
                    available = totalStudents,
                    required = markerCount
                });

            // 7. Create the session
            var session = new PresentationSession
            {
                BatchId = request.BatchId,
                RubricId = request.RubricId,
                LecturerId = lecturerId.Value,
                SessionDate = request.SessionDate,
                MarkerCount = markerCount
            };

            _context.PresentationSessions.Add(session);
            await _context.SaveChangesAsync();

            // 8. Randomly select markers
            var selectedStudents = await SelectRandomMarkers(
                request.BatchId, markerCount);

            var markers = new List<SelectedMarker>();
            foreach (var student in selectedStudents)
            {
                var (username, password) = GenerateTempCredentials();

                markers.Add(new SelectedMarker
                {
                    SessionId = session.SessionId,
                    StudentId = student.StudentId,
                    TempUsername = username,
                    TempPassword = password,
                    IsUsed = false,
                    AssignedAt = DateTime.UtcNow
                });
            }

            _context.SelectedMarkers.AddRange(markers);
            await _context.SaveChangesAsync();

            // 9. Return session with selected markers
            return CreatedAtAction(
                nameof(GetSession),
                new { id = session.SessionId },
                new
                {
                    sessionId = session.SessionId,
                    sessionDate = session.SessionDate,
                    batchId = session.BatchId,
                    batchName = batch.BatchName,
                    rubricId = session.RubricId,
                    rubricName = rubric.RubricName,
                    markerCount = session.MarkerCount,
                    markers = markers.Zip(selectedStudents, (m, s) => new
                    {
                        markerId = m.MarkerId,
                        studentId = s.StudentId,
                        studentName = $"{s.FirstName} {s.LastName}",
                        email = s.Email,
                        tempUsername = m.TempUsername,
                        tempPassword = m.TempPassword   // shown once only
                    })
                });
        }

        // ─────────────────────────────────────────────────────────────────
        // POST /api/sessions/{id}/select-markers
        // Re-trigger random marker selection (e.g. if a student is absent)
        // ─────────────────────────────────────────────────────────────────
        [HttpPost("{id}/select-markers")]
        public async Task<ActionResult> SelectMarkers(int id)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Find session
            var session = await _context.PresentationSessions
                .Include(s => s.Batch)
                    .ThenInclude(b => b.Students)
                .Include(s => s.SelectedMarkers)
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
                return NotFound(new { message = $"Session {id} not found" });

            // 2. Only the session's lecturer can re-select markers
            if (session.LecturerId != lecturerId)
                return Forbid();

            // 3. Check if any marker has already logged in
            var anyUsed = session.SelectedMarkers.Any(m => m.IsUsed);
            if (anyUsed)
                return Conflict(new
                {
                    message = "Cannot re-select markers — some markers have already logged in and submitted marks"
                });

            // 4. Remove existing markers
            _context.SelectedMarkers.RemoveRange(session.SelectedMarkers);
            await _context.SaveChangesAsync();

            // 5. Re-select randomly
            var selectedStudents = await SelectRandomMarkers(
                session.BatchId, session.MarkerCount);

            var markers = new List<SelectedMarker>();
            foreach (var student in selectedStudents)
            {
                var (username, password) = GenerateTempCredentials();

                markers.Add(new SelectedMarker
                {
                    SessionId = session.SessionId,
                    StudentId = student.StudentId,
                    TempUsername = username,
                    TempPassword = password,
                    IsUsed = false,
                    AssignedAt = DateTime.UtcNow
                });
            }

            _context.SelectedMarkers.AddRange(markers);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                sessionId = session.SessionId,
                markerCount = session.MarkerCount,
                message = $"Markers re-selected successfully",
                markers = markers.Zip(selectedStudents, (m, s) => new
                {
                    markerId = m.MarkerId,
                    studentId = s.StudentId,
                    studentName = $"{s.FirstName} {s.LastName}",
                    email = s.Email,
                    tempUsername = m.TempUsername,
                    tempPassword = m.TempPassword   // shown once only
                })
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // PUT /api/sessions/{id}
        // Update session date or rubric
        // ─────────────────────────────────────────────────────────────────
        [HttpPut("{id}")]
        public async Task<ActionResult> UpdateSession(
            int id, [FromBody] UpdateSessionDto request)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Find session
            var session = await _context.PresentationSessions
                .Include(s => s.Batch)
                .Include(s => s.Rubric)
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
                return NotFound(new { message = $"Session {id} not found" });

            if (session.LecturerId != lecturerId)
                return Forbid();

            // 2. Check marks not yet submitted
            var hasMarks = await _context.Marks
                .AnyAsync(m => m.SessionId == id);

            if (hasMarks)
                return Conflict(new
                {
                    message = "Cannot update session — marks have already been submitted"
                });

            // 3. Validate and update session date
            if (request.SessionDate.HasValue)
            {
                if (request.SessionDate.Value < DateOnly.FromDateTime(DateTime.UtcNow))
                    return BadRequest(new
                    {
                        message = "Session date cannot be in the past"
                    });

                session.SessionDate = request.SessionDate.Value;
            }

            // 4. Validate and update rubric
            if (request.RubricId.HasValue)
            {
                var rubricExists = await _context.Rubrics
                    .AnyAsync(r => r.RubricId == request.RubricId.Value);

                if (!rubricExists)
                    return NotFound(new
                    {
                        message = $"Rubric {request.RubricId} not found"
                    });

                session.RubricId = request.RubricId.Value;
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                sessionId = session.SessionId,
                sessionDate = session.SessionDate,
                batchId = session.BatchId,
                batchName = session.Batch.BatchName,
                rubricId = session.RubricId,
                rubricName = session.Rubric.RubricName,
                markerCount = session.MarkerCount
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // DELETE /api/sessions/{id}
        // Cancel a session
        // ─────────────────────────────────────────────────────────────────
        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteSession(int id)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Find session
            var session = await _context.PresentationSessions
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
                return NotFound(new { message = $"Session {id} not found" });

            if (session.LecturerId != lecturerId)
                return Forbid();

            // 2. Block deletion if marks already submitted
            var hasMarks = await _context.Marks
                .AnyAsync(m => m.SessionId == id);

            if (hasMarks)
                return Conflict(new
                {
                    message = "Cannot cancel session — marks have already been submitted"
                });

            // 3. Delete session
            // SelectedMarkers cascade automatically via FK
            _context.PresentationSessions.Remove(session);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = $"Session {id} cancelled successfully"
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // GET /api/sessions/{id}/results
        // Get aggregated marking results for a session
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("{id}/results")]
        public async Task<ActionResult> GetSessionResults(int id)
        {
            // 1. Check session exists
            var session = await _context.PresentationSessions
                .Include(s => s.Batch)
                .Include(s => s.Rubric)
                    .ThenInclude(r => r.RubricCriteria.OrderBy(c => c.SortOrder))
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
                return NotFound(new { message = $"Session {id} not found" });

            // 2. Get all marks for this session
            var marks = await _context.Marks
                .Where(m => m.SessionId == id)
                .ToListAsync();

            if (!marks.Any())
                return Ok(new
                {
                    sessionId = session.SessionId,
                    batchName = session.Batch.BatchName,
                    rubricName = session.Rubric.RubricName,
                    message = "No marks submitted yet",
                    results = Array.Empty<object>()
                });

            // 3. Build results per criterion
            var results = session.Rubric.RubricCriteria.Select(criteria =>
            {
                var criteriaMarks = marks.Where(m => m.CriteriaId == criteria.CriteriaId).ToList();
                var studentMarks = criteriaMarks.Where(m => m.MarkerType == "Student").ToList();
                var lecturerMarks = criteriaMarks.Where(m => m.MarkerType == "Lecturer").ToList();

                return new
                {
                    criteriaId = criteria.CriteriaId,
                    criteriaName = criteria.CriteriaName,
                    maxScore = criteria.MaxScore,

                    // All markers combined
                    averageScore = criteriaMarks.Any()
                        ? Math.Round(criteriaMarks.Average(m => m.Score), 2)
                        : 0,
                    totalSubmissions = criteriaMarks.Count,

                    // Student markers only
                    studentAverage = studentMarks.Any()
                        ? Math.Round(studentMarks.Average(m => m.Score), 2)
                        : 0,
                    studentSubmissions = studentMarks.Count,

                    // Lecturer only
                    lecturerAverage = lecturerMarks.Any()
                        ? Math.Round(lecturerMarks.Average(m => m.Score), 2)
                        : 0,
                    lecturerSubmissions = lecturerMarks.Count
                };
            }).ToList();

            // 4. Calculate overall totals
            var totalMaxScore = session.Rubric.RubricCriteria.Sum(c => c.MaxScore);
            var overallAverage = results.Any()
                ? Math.Round(results.Average(r => r.averageScore), 2)
                : 0;
            var overallPercentage = totalMaxScore > 0
                ? Math.Round((overallAverage / totalMaxScore) * 100, 2)
                : 0;

            return Ok(new
            {
                sessionId = session.SessionId,
                sessionDate = session.SessionDate,
                batchName = session.Batch.BatchName,
                rubricName = session.Rubric.RubricName,
                totalMaxScore,
                overallAverage,
                overallPercentage = $"{overallPercentage}%",
                totalMarksSubmitted = marks.Count,
                results
            });
        }
    }
}
