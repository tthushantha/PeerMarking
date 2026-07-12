using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PeerMarking.DTOs;
using PeerMarking.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace PeerMarking.Controllers
{

    [ApiController]
    [Route("api")]
    public class MarkersController : ControllerBase
    {
        private readonly PeerMarkingDbContext _context;
        private readonly IConfiguration _config;

        public MarkersController(
            PeerMarkingDbContext context,
            IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        // ── Helper: get current lecturer ID from JWT ──────────────────────
        private int? GetCurrentLecturerId()
        {
            var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idStr, out int id) ? id : null;
        }

        // ── Helper: get current marker ID from marker token ───────────────
        private int? GetCurrentMarkerId()
        {
            var idStr = User.FindFirstValue("markerId");
            return int.TryParse(idStr, out int id) ? id : null;
        }

        // ── Helper: check if current token is a marker token ─────────────
        private bool IsMarkerToken()
        {
            //return User.FindFirstValue("role") == "Marker";
            return User.FindFirstValue(ClaimTypes.Role) == "Marker";
        }

        // ── Helper: generate marker JWT token ─────────────────────────────
        private string GenerateMarkerToken(SelectedMarker marker)
        {
            var secretKey = _config["JwtSettings:SecretKey"]!;
            var issuer = _config["JwtSettings:Issuer"]!;
            var audience = _config["JwtSettings:Audience"]!;

            var key = new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(secretKey));
            var creds = new SigningCredentials(
                            key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Jti,
                              Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.NameIdentifier,
                              marker.MarkerId.ToString()),
                new Claim("markerId",
                              marker.MarkerId.ToString()),
                new Claim("studentId",
                              marker.StudentId.ToString()),
                new Claim("sessionId",
                              marker.SessionId.ToString()),
                new Claim("role", "Marker"),
            };

            // Marker token expires at end of day — session day only
            var expiry = DateTime.UtcNow.Date.AddDays(1).AddSeconds(-1);

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: expiry,
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        // ─────────────────────────────────────────────────────────────────
        // POST /api/markers/login
        // Student marker login using temp credentials — returns temp token
        // ─────────────────────────────────────────────────────────────────
        [HttpPost("markers/login")]
        [AllowAnonymous]
        public async Task<ActionResult> MarkerLogin(
            [FromBody] MarkerLoginDto request)
        {
            // 1. Validate request
            if (string.IsNullOrWhiteSpace(request.TempUsername) ||
                string.IsNullOrWhiteSpace(request.TempPassword))
                return BadRequest(new
                {
                    message = "TempUsername and TempPassword are required"
                });

            // 2. Find marker by temp username
            var marker = await _context.SelectedMarkers
                .Include(m => m.Student)
                .Include(m => m.Session)
                    .ThenInclude(s => s.Rubric)
                        .ThenInclude(r => r.RubricCriteria
                            .OrderBy(c => c.SortOrder))
                .Include(m => m.Session)
                    .ThenInclude(s => s.Batch)
                .FirstOrDefaultAsync(m =>
                    m.TempUsername == request.TempUsername.Trim());

            // 3. Username not found
            if (marker == null)
                return Unauthorized(new
                {
                    message = "Invalid credentials"
                });

            // 4. Verify password
            if (marker.TempPassword != request.TempPassword)
                return Unauthorized(new
                {
                    message = "Invalid credentials"
                });

            // 5. Check if already used
            if (marker.IsUsed)
                return Conflict(new
                {
                    message = "These credentials have already been used. Contact your lecturer to reset."
                });

            // 6. Mark as used and record timestamp
            marker.IsUsed = true;
            marker.UsedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // 7. Generate marker-scoped token
            var token = GenerateMarkerToken(marker);

            return Ok(new
            {
                token = token,
                markerId = marker.MarkerId,
                studentId = marker.StudentId,
                studentName = $"{marker.Student.FirstName} {marker.Student.LastName}",
                sessionId = marker.SessionId,
                expiresAt = DateTime.UtcNow.Date.AddDays(1).AddSeconds(-1),

                // Return session + rubric so frontend can show marking form immediately
                session = new
                {
                    sessionId = marker.Session.SessionId,
                    sessionDate = marker.Session.SessionDate,
                    batchName = marker.Session.Batch.BatchName,
                    rubric = new
                    {
                        rubricId = marker.Session.Rubric.RubricId,
                        rubricName = marker.Session.Rubric.RubricName,
                        totalMaxScore = marker.Session.Rubric.RubricCriteria
                            .Sum(c => c.MaxScore),
                        criteria = marker.Session.Rubric.RubricCriteria
                            .Select(c => new
                            {
                                criteriaId = c.CriteriaId,
                                criteriaName = c.CriteriaName,
                                maxScore = c.MaxScore,
                                description = c.Description,
                                sortOrder = c.SortOrder
                            })
                    }
                }
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // GET /api/markers/{id}/session
        // Get session & rubric for the logged-in marker
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("markers/{id}/session")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<ActionResult> GetMarkerSession(int id)
        {
            // 1. Confirm this is a marker token
            if (!IsMarkerToken())
                return Forbid();

            // 2. Confirm token matches requested marker ID
            var tokenMarkerId = GetCurrentMarkerId();
            if (tokenMarkerId != id)
                return Forbid();

            // 3. Find marker with session + rubric
            var marker = await _context.SelectedMarkers
                .Include(m => m.Student)
                .Include(m => m.Session)
                    .ThenInclude(s => s.Rubric)
                        .ThenInclude(r => r.RubricCriteria
                            .OrderBy(c => c.SortOrder))
                .Include(m => m.Session)
                    .ThenInclude(s => s.Batch)
                .Include(m => m.Session)
                    .ThenInclude(s => s.Lecturer)
                .FirstOrDefaultAsync(m => m.MarkerId == id);

            if (marker == null)
                return NotFound(new { message = $"Marker {id} not found" });

            // 4. Check if marks already submitted by this marker
            var marksSubmitted = await _context.Marks
                .Where(m => m.SessionId == marker.SessionId
                         && m.MarkedBy == marker.MarkerId
                         && m.MarkerType == "Student")
                .CountAsync();

            var totalCriteria = marker.Session.Rubric.RubricCriteria.Count;

            return Ok(new
            {
                markerId = marker.MarkerId,
                studentId = marker.StudentId,
                studentName = $"{marker.Student.FirstName} {marker.Student.LastName}",
                assignedAt = marker.AssignedAt,

                session = new
                {
                    sessionId = marker.Session.SessionId,
                    sessionDate = marker.Session.SessionDate,
                    batchName = marker.Session.Batch.BatchName,
                    lecturerName = $"{marker.Session.Lecturer.FirstName} {marker.Session.Lecturer.LastName}",

                    rubric = new
                    {
                        rubricId = marker.Session.Rubric.RubricId,
                        rubricName = marker.Session.Rubric.RubricName,
                        totalMaxScore = marker.Session.Rubric.RubricCriteria.Sum(c => c.MaxScore),
                        criteria = marker.Session.Rubric.RubricCriteria.Select(c => new
                        {
                            criteriaId = c.CriteriaId,
                            criteriaName = c.CriteriaName,
                            maxScore = c.MaxScore,
                            description = c.Description,
                            sortOrder = c.SortOrder
                        })
                    }
                },

                // Marking progress
                markingStatus = new
                {
                    marksSubmitted,
                    totalCriteria,
                    isComplete = marksSubmitted >= totalCriteria,
                    remaining = Math.Max(0, totalCriteria - marksSubmitted)
                }
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // GET /api/sessions/{id}/markers
        // List all selected markers for a session — lecturer only
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("sessions/{id}/markers")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<ActionResult> GetSessionMarkers(int id)
        {
            // 1. Confirm this is a lecturer token
            if (IsMarkerToken())
                return Forbid();

            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 2. Check session exists
            var session = await _context.PresentationSessions
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
                return NotFound(new { message = $"Session {id} not found" });

            // 3. Only session's lecturer can view markers
            if (session.LecturerId != lecturerId)
                return Forbid();

            // 4. Get all markers for this session
            var markers = await _context.SelectedMarkers
                .Include(m => m.Student)
                .Where(m => m.SessionId == id)
                .OrderBy(m => m.AssignedAt)
                .Select(m => new
                {
                    markerId = m.MarkerId,
                    studentId = m.StudentId,
                    studentName = m.Student.FirstName + " " + m.Student.LastName,
                    email = m.Student.Email,
                    tempUsername = m.TempUsername,

                    // Password shown only to lecturer — never to other students
                    tempPassword = m.TempPassword,

                    isUsed = m.IsUsed,
                    assignedAt = m.AssignedAt,
                    usedAt = m.UsedAt,

                    // Marks submitted count for this marker
                    marksSubmitted = _context.Marks
                        .Count(mk => mk.SessionId == id
                                  && mk.MarkedBy == m.MarkerId
                                  && mk.MarkerType == "Student")
                })
                .ToListAsync();

            return Ok(new
            {
                sessionId = id,
                totalMarkers = markers.Count,
                completedCount = markers.Count(m => m.isUsed),
                markers
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // PATCH /api/sessions/{id}/markers/{mid}/reset
        // Reset & re-issue temp credentials for a marker
        // ─────────────────────────────────────────────────────────────────
        [HttpPatch("sessions/{id}/markers/{mid}/reset")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<ActionResult> ResetMarkerCredentials(int id, int mid)
        {
            // 1. Confirm this is a lecturer token
            if (IsMarkerToken())
                return Forbid();

            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 2. Check session exists and belongs to lecturer
            var session = await _context.PresentationSessions
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
                return NotFound(new { message = $"Session {id} not found" });

            if (session.LecturerId != lecturerId)
                return Forbid();

            // 3. Find the marker
            var marker = await _context.SelectedMarkers
                .Include(m => m.Student)
                .FirstOrDefaultAsync(m => m.MarkerId == mid
                                       && m.SessionId == id);

            if (marker == null)
                return NotFound(new
                {
                    message = $"Marker {mid} not found in Session {id}"
                });

            // 4. Check if marker already submitted all marks
            var rubricCriteriaCount = await _context.PresentationSessions
                .Where(s => s.SessionId == id)
                .Select(s => s.Rubric.RubricCriteria.Count())
                .FirstOrDefaultAsync();

            var marksSubmitted = await _context.Marks
                .CountAsync(m => m.SessionId == id
                              && m.MarkedBy == mid
                              && m.MarkerType == "Student");

            if (marksSubmitted >= rubricCriteriaCount)
                return Conflict(new
                {
                    message = "Cannot reset — marker has already submitted all marks"
                });

            // 5. Generate new temp credentials
            var newUsername = $"mrk_{Guid.NewGuid().ToString("N")[..6]}";
            var newPassword = $"{Guid.NewGuid().ToString("N")[..4]}@{Guid.NewGuid().ToString("N")[..4]}";

            // 6. Update marker credentials and reset used status
            marker.TempUsername = newUsername;
            marker.TempPassword = newPassword;
            marker.IsUsed = false;
            marker.UsedAt = null;
            marker.AssignedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                markerId = marker.MarkerId,
                studentId = marker.StudentId,
                studentName = $"{marker.Student.FirstName} {marker.Student.LastName}",
                tempUsername = marker.TempUsername,
                tempPassword = marker.TempPassword,   // shown once to lecturer
                isUsed = marker.IsUsed,
                assignedAt = marker.AssignedAt,
                message = "Credentials reset successfully — share new credentials with student"
            });
        }
    }
}
