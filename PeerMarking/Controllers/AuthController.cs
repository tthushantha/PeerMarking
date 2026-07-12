using BCrypt.Net;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PeerMarking.DTOs;
using PeerMarking.Models;
using PeerMarking.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace PeerMarking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly PeerMarkingDbContext _context;
        private readonly IConfiguration _config;
        private readonly TokenBlacklistService _blacklist;

        public AuthController(
            PeerMarkingDbContext context,
            IConfiguration config,
            TokenBlacklistService blacklist)
        {
            _context = context;
            _config = config;
            _blacklist = blacklist;
        }

        //Testing endpoint to verify JWT token is valid
        [HttpPost("seed-test-lecturer")]
        [AllowAnonymous]
        public async Task<ActionResult> SeedTestLecturer()
        {
            var lecturer = new Lecturer
            {
                FirstName = "Test3",
                LastName = "Lecturer3",
                Email = "test3@ais.ac.nz",
                IsActive = true
            };
            _context.Lecturers.Add(lecturer);
            await _context.SaveChangesAsync();

            var passwordHash = BCrypt.Net.BCrypt.HashPassword("Test@1234"); // ← store in variable

            _context.LecturerAuths.Add(new LecturerAuth
            {
                LecturerId = lecturer.LecturerId,
                Username = "lecturer03",
                PasswordHash = passwordHash, 
                IsActive = true
            });
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Test lecturer created",
                username = "lecturer03",
                password = "Test@1234",
                passwordHash = passwordHash
            });
        }

        // ── POST /api/auth/login ──────────────────────────────────────────
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<ActionResult> Login([FromBody] LoginDto request)
        {
            // 1. Find lecturer by username
            var auth = await _context.LecturerAuths
                .Include(a => a.Lecturer)
                .FirstOrDefaultAsync(a => a.Username == request.Username);

            // 2. Username not found
            if (auth == null)
                return Unauthorized(new { message = "Invalid username or password" });

            // 3. Account locked
            if (auth.LockedUntil.HasValue && auth.LockedUntil > DateTime.UtcNow)
                return Unauthorized(new
                {
                    message = "Account locked due to too many failed attempts",
                    lockedUntil = auth.LockedUntil
                });

            // 4. Account inactive
            if (!auth.IsActive || !auth.Lecturer.IsActive)
                return Unauthorized(new { message = "Account is inactive" });

            // 5. Verify password using BCrypt
            bool passwordValid = BCrypt.Net.BCrypt.Verify(request.Password, auth.PasswordHash);

            if (!passwordValid)
            {
                // Increment failed attempts — lock after 5
                auth.FailedLogins++;
                if (auth.FailedLogins >= 5)
                    auth.LockedUntil = DateTime.UtcNow.AddMinutes(15);

                await _context.SaveChangesAsync();

                return Unauthorized(new
                {
                    message = "Invalid username or password",
                    attemptsLeft = Math.Max(0, 5 - auth.FailedLogins)
                });
            }

            // 6. Reset failed logins on success
            auth.FailedLogins = 0;
            auth.LockedUntil = null;
            auth.LastLoginAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // 7. Generate JWT token
            var token = GenerateToken(auth);
            var expiryMins = int.Parse(_config["JwtSettings:ExpiryMinutes"]!);

            return Ok(new
            {
                token = token,
                lecturerId = auth.Lecturer.LecturerId,
                name = $"{auth.Lecturer.FirstName} {auth.Lecturer.LastName}",
                email = auth.Lecturer.Email,
                expiresAt = DateTime.UtcNow.AddMinutes(expiryMins)
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // POST /api/auth/logout
        // Invalidate current session / token
        // ─────────────────────────────────────────────────────────────────
        [HttpPost("logout")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public ActionResult Logout()
        {
            // Extract the unique token ID (jti) and expiry from the current token
            var jti = User.FindFirstValue(JwtRegisteredClaimNames.Jti);
            var expClaim = User.FindFirstValue(JwtRegisteredClaimNames.Exp);

            if (jti != null && expClaim != null)
            {
                var expiry = DateTimeOffset
                    .FromUnixTimeSeconds(long.Parse(expClaim))
                    .UtcDateTime;

                // Add to blacklist — token rejected on all future requests
                _blacklist.Blacklist(jti, expiry);
            }

            return Ok(new { message = "Logged out successfully" });
        }

        // ── POST /api/auth/change-password ────────────────────────────────
        // This endpoint allows a lecturer to change their password
        [HttpPost("change-password")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<ActionResult> ChangePassword(
    [FromBody] ChangePasswordDto request)
        {
            // 1. Get current lecturer ID from JWT claims
            var lecturerIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(lecturerIdStr, out int lecturerId))
                return Unauthorized(new { message = "Invalid token" });

            // 2. Find auth record
            var auth = await _context.LecturerAuths
                .FirstOrDefaultAsync(a => a.LecturerId == lecturerId);

            if (auth == null)
                return NotFound(new { message = "Lecturer not found" });

            // 3. Verify current password
            bool currentValid = BCrypt.Net.BCrypt.Verify(
                request.CurrentPassword, auth.PasswordHash);

            if (!currentValid)
                return BadRequest(new { message = "Current password is incorrect" });

            // 4. Validate new password
            if (string.IsNullOrWhiteSpace(request.NewPassword) ||
                request.NewPassword.Length < 8)
                return BadRequest(new
                {
                    message = "New password must be at least 8 characters"
                });

            if (request.NewPassword == request.CurrentPassword)
                return BadRequest(new
                {
                    message = "New password must be different from current password"
                });

            // 5. Hash and save new password
            auth.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            auth.PasswordChangedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Password changed successfully" });
        }


        // ─────────────────────────────────────────────────────────────────
        // GET /api/auth/me
        // Get current logged-in lecturer profile
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("me")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<ActionResult> Me()
        {
            // Get lecturerId from JWT claims
            var lecturerIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(lecturerIdStr, out int lecturerId))
                return Unauthorized(new { message = "Invalid token" });

            var lecturer = await _context.Lecturers
                .Include(l => l.LecturerAuth)
                .FirstOrDefaultAsync(l => l.LecturerId == lecturerId);

            if (lecturer == null)
                return NotFound(new { message = "Lecturer not found" });

            return Ok(new
            {
                lecturerId = lecturer.LecturerId,
                firstName = lecturer.FirstName,
                lastName = lecturer.LastName,
                fullName = $"{lecturer.FirstName} {lecturer.LastName}",
                email = lecturer.Email,
                username = lecturer.LecturerAuth?.Username,
                isActive = lecturer.IsActive,
                lastLoginAt = lecturer.LecturerAuth?.LastLoginAt,
                passwordChangedAt = lecturer.LecturerAuth?.PasswordChangedAt,
                createdAt = lecturer.CreatedAt
            });
        }

        // ── Private: Generate JWT token ───────────────────────────────────
        private string GenerateToken(LecturerAuth auth)
        {
            var secretKey = _config["JwtSettings:SecretKey"]!;
            var issuer = _config["JwtSettings:Issuer"]!;
            var audience = _config["JwtSettings:Audience"]!;
            var expiryMins = int.Parse(_config["JwtSettings:ExpiryMinutes"]!);

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(JwtRegisteredClaimNames.Sub, auth.LecturerId.ToString()),
                new Claim(ClaimTypes.NameIdentifier,   auth.LecturerId.ToString()),
                new Claim(ClaimTypes.Name,             auth.Username),
                new Claim(ClaimTypes.Email,            auth.Lecturer.Email),
                new Claim("firstName",                 auth.Lecturer.FirstName),
                new Claim("lastName",                  auth.Lecturer.LastName),
                new Claim(ClaimTypes.Role,"Lecturer")
            };

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(expiryMins),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
