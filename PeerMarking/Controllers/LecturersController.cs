using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PeerMarking.DTOs;
using PeerMarking.Models;

namespace PeerMarking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class LecturersController : ControllerBase
    {
        private readonly PeerMarkingDbContext _context;

        public LecturersController(PeerMarkingDbContext context)
        {
            _context = context;
        }

        // ── POST /api/lecturers ───────────────────────────────────────────
        [HttpPost]
        public async Task<ActionResult> CreateLecturer(
            [FromBody] CreateLecturerDto request)
        {
            // ── 1. Validate required fields ───────────────────────────────
            if (string.IsNullOrWhiteSpace(request.FirstName) ||
                string.IsNullOrWhiteSpace(request.LastName) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Username) ||
                string.IsNullOrWhiteSpace(request.Password))
                return BadRequest(new { message = "All fields are required" });

            // ── 2. Validate password length ───────────────────────────────
            if (request.Password.Length < 8)
                return BadRequest(new
                {
                    message = "Password must be at least 8 characters"
                });

            // ── 3. Check duplicate email ──────────────────────────────────
            var emailExists = await _context.Lecturers
                .AnyAsync(l => l.Email == request.Email);

            if (emailExists)
                return Conflict(new
                {
                    message = $"Email '{request.Email}' is already registered"
                });

            // ── 4. Check duplicate username ───────────────────────────────
            var usernameExists = await _context.LecturerAuths
                .AnyAsync(a => a.Username == request.Username);

            if (usernameExists)
                return Conflict(new
                {
                    message = $"Username '{request.Username}' is already taken"
                });

            // ── 5. Create lecturer profile ────────────────────────────────
            var lecturer = new Lecturer
            {
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = request.Email.Trim().ToLower(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.Lecturers.Add(lecturer);
            await _context.SaveChangesAsync();

            // ── 6. Create auth record with hashed password ────────────────
            _context.LecturerAuths.Add(new LecturerAuth
            {
                LecturerId = lecturer.LecturerId,
                Username = request.Username.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                IsActive = true,
                FailedLogins = 0,
                PasswordChangedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetLecturer),
                new { id = lecturer.LecturerId },
                new
                {
                    lecturerId = lecturer.LecturerId,
                    firstName = lecturer.FirstName,
                    lastName = lecturer.LastName,
                    email = lecturer.Email,
                    username = request.Username,
                    isActive = lecturer.IsActive,
                    createdAt = lecturer.CreatedAt
                });
        }

        // ── GET /api/lecturers ────────────────────────────────────────────
        [HttpGet]
        public async Task<ActionResult> GetAllLecturers()
        {
            var lecturers = await _context.Lecturers
                .Include(l => l.LecturerAuth)
                .OrderBy(l => l.LastName)
                .Select(l => new
                {
                    lecturerId = l.LecturerId,
                    firstName = l.FirstName,
                    lastName = l.LastName,
                    fullName = l.FirstName + " " + l.LastName,
                    email = l.Email,
                    username = l.LecturerAuth != null ? l.LecturerAuth.Username : null,
                    isActive = l.IsActive,
                    lastLoginAt = l.LecturerAuth != null ? l.LecturerAuth.LastLoginAt : null,
                    createdAt = l.CreatedAt
                })
                .ToListAsync();

            return Ok(lecturers);
        }

        // ── GET /api/lecturers/{id} ───────────────────────────────────────
        [HttpGet("{id}")]
        public async Task<ActionResult> GetLecturer(int id)
        {
            var lecturer = await _context.Lecturers
                .Include(l => l.LecturerAuth)
                .FirstOrDefaultAsync(l => l.LecturerId == id);

            if (lecturer == null)
                return NotFound(new { message = $"Lecturer {id} not found" });

            return Ok(new
            {
                lecturerId = lecturer.LecturerId,
                firstName = lecturer.FirstName,
                lastName = lecturer.LastName,
                fullName = $"{lecturer.FirstName} {lecturer.LastName}",
                email = lecturer.Email,
                username = lecturer.LecturerAuth?.Username,
                isActive = lecturer.IsActive,
                failedLogins = lecturer.LecturerAuth?.FailedLogins,
                lockedUntil = lecturer.LecturerAuth?.LockedUntil,
                lastLoginAt = lecturer.LecturerAuth?.LastLoginAt,
                passwordChangedAt = lecturer.LecturerAuth?.PasswordChangedAt,
                createdAt = lecturer.CreatedAt
            });
        }

        // ── PUT /api/lecturers/{id} ───────────────────────────────────────
        [HttpPut("{id}")]
        public async Task<ActionResult> UpdateLecturer(
            int id, [FromBody] UpdateLecturerDto request)
        {
            // ── 1. Find lecturer ──────────────────────────────────────────
            var lecturer = await _context.Lecturers.FindAsync(id);

            if (lecturer == null)
                return NotFound(new { message = $"Lecturer {id} not found" });

            // ── 2. Check duplicate email (exclude current lecturer) ────────
            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                var emailTaken = await _context.Lecturers
                    .AnyAsync(l => l.Email == request.Email.Trim().ToLower()
                                && l.LecturerId != id);

                if (emailTaken)
                    return Conflict(new
                    {
                        message = $"Email '{request.Email}' is already in use"
                    });
            }

            // ── 3. Apply only provided fields (partial update) ─────────────
            if (!string.IsNullOrWhiteSpace(request.FirstName))
                lecturer.FirstName = request.FirstName.Trim();

            if (!string.IsNullOrWhiteSpace(request.LastName))
                lecturer.LastName = request.LastName.Trim();

            if (!string.IsNullOrWhiteSpace(request.Email))
                lecturer.Email = request.Email.Trim().ToLower();

            await _context.SaveChangesAsync();

            return Ok(new
            {
                lecturerId = lecturer.LecturerId,
                firstName = lecturer.FirstName,
                lastName = lecturer.LastName,
                fullName = $"{lecturer.FirstName} {lecturer.LastName}",
                email = lecturer.Email
            });
        }

        // ── PATCH /api/lecturers/{id}/status ─────────────────────────────
        [HttpPatch("{id}/status")]
        public async Task<ActionResult> UpdateLecturerStatus(
            int id, [FromBody] UpdateLecturerStatusDto request)
        {
            // ── 1. Find lecturer + auth ───────────────────────────────────
            var lecturer = await _context.Lecturers
                .Include(l => l.LecturerAuth)
                .FirstOrDefaultAsync(l => l.LecturerId == id);

            if (lecturer == null)
                return NotFound(new { message = $"Lecturer {id} not found" });

            // ── 2. Prevent deactivating yourself ──────────────────────────
            var currentLecturerIdStr = User.FindFirst(
                System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            if (int.TryParse(currentLecturerIdStr, out int currentLecturerId)
                && currentLecturerId == id
                && !request.IsActive)
                return BadRequest(new
                {
                    message = "You cannot deactivate your own account"
                });

            // ── 3. Update status on both tables ───────────────────────────
            lecturer.IsActive = request.IsActive;

            if (lecturer.LecturerAuth != null)
            {
                lecturer.LecturerAuth.IsActive = request.IsActive;

                // If deactivating — also clear any lock so it deactivates cleanly
                if (!request.IsActive)
                {
                    lecturer.LecturerAuth.FailedLogins = 0;
                    lecturer.LecturerAuth.LockedUntil = null;
                }
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                lecturerId = lecturer.LecturerId,
                fullName = $"{lecturer.FirstName} {lecturer.LastName}",
                isActive = lecturer.IsActive,
                message = request.IsActive
                    ? $"Lecturer {id} has been activated"
                    : $"Lecturer {id} has been deactivated"
            });
        }
    }
}
