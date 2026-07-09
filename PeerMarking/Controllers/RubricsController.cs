using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PeerMarking.DTOs;
using PeerMarking.Models;
using System.Security.Claims;

namespace PeerMarking.Controllers
{

    [ApiController]
    [Route("api/[controller]")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class RubricsController : ControllerBase
    {

        private readonly PeerMarkingDbContext _context;

        public RubricsController(PeerMarkingDbContext context)
        {
            _context = context;
        }

        // ── Helper: get current lecturer ID from JWT ──────────────────────
        private int? GetCurrentLecturerId()
        {
            var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idStr, out int id) ? id : null;
        }

        // ─────────────────────────────────────────────────────────────────
        // GET /api/rubrics
        // Get all rubrics for the logged-in lecturer
        // ─────────────────────────────────────────────────────────────────
        [HttpGet]
        public async Task<ActionResult> GetAllRubrics()
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            var rubrics = await _context.Rubrics
                .Where(r => r.CreatedBy == lecturerId)
                .Select(r => new
                {
                    rubricId = r.RubricId,
                    rubricName = r.RubricName,
                    createdBy = r.CreatedBy,
                    createdDate = r.CreatedDate,
                    criteriaCount = r.RubricCriteria.Count(),
                    totalMaxScore = r.RubricCriteria.Sum(c => c.MaxScore)
                })
                .OrderByDescending(r => r.createdDate)
                .ToListAsync();

            return Ok(rubrics);
        }

        // ─────────────────────────────────────────────────────────────────
        // GET /api/rubrics/{id}
        // Get rubric with all its criteria
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("{id}")]
        public async Task<ActionResult> GetRubric(int id)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            var rubric = await _context.Rubrics
                .Include(r => r.RubricCriteria.OrderBy(c => c.SortOrder))
                .FirstOrDefaultAsync(r => r.RubricId == id);

            if (rubric == null)
                return NotFound(new { message = $"Rubric {id} not found" });

            // Lecturers can only view their own rubrics
            if (rubric.CreatedBy != lecturerId)
                return Forbid();

            return Ok(new
            {
                rubricId = rubric.RubricId,
                rubricName = rubric.RubricName,
                createdBy = rubric.CreatedBy,
                createdDate = rubric.CreatedDate,
                totalMaxScore = rubric.RubricCriteria.Sum(c => c.MaxScore),
                criteria = rubric.RubricCriteria.Select(c => new
                {
                    criteriaId = c.CriteriaId,
                    criteriaName = c.CriteriaName,
                    maxScore = c.MaxScore,
                    description = c.Description,
                    sortOrder = c.SortOrder
                })
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // POST /api/rubrics
        // Create a new rubric with criteria
        // ─────────────────────────────────────────────────────────────────
        [HttpPost]
        public async Task<ActionResult> CreateRubric(
            [FromBody] CreateRubricDto request)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Validate rubric name
            if (string.IsNullOrWhiteSpace(request.RubricName))
                return BadRequest(new { message = "RubricName is required" });

            // 2. Check duplicate rubric name for this lecturer
            var exists = await _context.Rubrics
                .AnyAsync(r => r.RubricName == request.RubricName.Trim()
                            && r.CreatedBy == lecturerId);
            if (exists)
                return Conflict(new
                {
                    message = $"Rubric '{request.RubricName}' already exists"
                });

            // 3. Validate criteria if provided
            if (request.Criteria != null && request.Criteria.Any())
            {
                var invalidCriteria = request.Criteria
                    .Where(c => string.IsNullOrWhiteSpace(c.CriteriaName)
                             || c.MaxScore <= 0)
                    .ToList();

                if (invalidCriteria.Any())
                    return BadRequest(new
                    {
                        message = "Each criterion must have a name and a MaxScore greater than 0"
                    });
            }

            // 4. Create rubric
            var rubric = new Rubric
            {
                RubricName = request.RubricName.Trim(),
                CreatedBy = lecturerId.Value,
                CreatedDate = DateOnly.FromDateTime(DateTime.UtcNow)
            };

            _context.Rubrics.Add(rubric);
            await _context.SaveChangesAsync();

            // 5. Add criteria if provided
            if (request.Criteria != null && request.Criteria.Any())
            {
                var sortOrder = 1;
                foreach (var c in request.Criteria)
                {
                    _context.RubricCriteria.Add(new RubricCriterion
                    {
                        RubricId = rubric.RubricId,
                        CriteriaName = c.CriteriaName.Trim(),
                        MaxScore = c.MaxScore,
                        Description = c.Description?.Trim(),
                        SortOrder = sortOrder++
                    });
                }
                await _context.SaveChangesAsync();
            }

            // 6. Return created rubric with criteria
            var created = await _context.Rubrics
                .Include(r => r.RubricCriteria.OrderBy(c => c.SortOrder))
                .FirstOrDefaultAsync(r => r.RubricId == rubric.RubricId);

            return CreatedAtAction(
                nameof(GetRubric),
                new { id = rubric.RubricId },
                new
                {
                    rubricId = created!.RubricId,
                    rubricName = created.RubricName,
                    createdDate = created.CreatedDate,
                    totalMaxScore = created.RubricCriteria.Sum(c => c.MaxScore),
                    criteria = created.RubricCriteria.Select(c => new
                    {
                        criteriaId = c.CriteriaId,
                        criteriaName = c.CriteriaName,
                        maxScore = c.MaxScore,
                        description = c.Description,
                        sortOrder = c.SortOrder
                    })
                });
        }

        // ─────────────────────────────────────────────────────────────────
        // POST /api/rubrics/{id}/criteria
        // Add a new criterion to an existing rubric
        // ─────────────────────────────────────────────────────────────────
        [HttpPost("{id}/criteria")]
        public async Task<ActionResult> AddCriteria(
            int id, [FromBody] CreateCriteriaDto request)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Check rubric exists and belongs to lecturer
            var rubric = await _context.Rubrics
                .Include(r => r.RubricCriteria)
                .FirstOrDefaultAsync(r => r.RubricId == id);

            if (rubric == null)
                return NotFound(new { message = $"Rubric {id} not found" });

            if (rubric.CreatedBy != lecturerId)
                return Forbid();

            // 2. Validate
            if (string.IsNullOrWhiteSpace(request.CriteriaName))
                return BadRequest(new { message = "CriteriaName is required" });

            if (request.MaxScore <= 0)
                return BadRequest(new
                {
                    message = "MaxScore must be greater than 0"
                });

            // 3. Check duplicate criteria name within same rubric
            var criteriaExists = rubric.RubricCriteria
                .Any(c => c.CriteriaName.ToLower() == request.CriteriaName.Trim().ToLower());

            if (criteriaExists)
                return Conflict(new
                {
                    message = $"Criteria '{request.CriteriaName}' already exists in this rubric"
                });

            // 4. Set sort order to end of list
            var nextSortOrder = rubric.RubricCriteria.Any()
                ? rubric.RubricCriteria.Max(c => c.SortOrder) + 1
                : 1;

            // 5. Add criterion
            var criteria = new RubricCriterion
            {
                RubricId = id,
                CriteriaName = request.CriteriaName.Trim(),
                MaxScore = request.MaxScore,
                Description = request.Description?.Trim(),
                SortOrder = nextSortOrder
            };

            _context.RubricCriteria.Add(criteria);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                criteriaId = criteria.CriteriaId,
                rubricId = criteria.RubricId,
                criteriaName = criteria.CriteriaName,
                maxScore = criteria.MaxScore,
                description = criteria.Description,
                sortOrder = criteria.SortOrder
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // PUT /api/rubrics/{id}
        // Update rubric name
        // ─────────────────────────────────────────────────────────────────
        [HttpPut("{id}")]
        public async Task<ActionResult> UpdateRubric(
            int id, [FromBody] UpdateRubricDto request)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Find rubric
            var rubric = await _context.Rubrics.FindAsync(id);

            if (rubric == null)
                return NotFound(new { message = $"Rubric {id} not found" });

            if (rubric.CreatedBy != lecturerId)
                return Forbid();

            // 2. Validate
            if (string.IsNullOrWhiteSpace(request.RubricName))
                return BadRequest(new { message = "RubricName is required" });

            // 3. Check duplicate name (exclude current rubric)
            var nameExists = await _context.Rubrics
                .AnyAsync(r => r.RubricName == request.RubricName.Trim()
                            && r.CreatedBy == lecturerId
                            && r.RubricId != id);

            if (nameExists)
                return Conflict(new
                {
                    message = $"Rubric '{request.RubricName}' already exists"
                });

            // 4. Update and save
            rubric.RubricName = request.RubricName.Trim();
            await _context.SaveChangesAsync();

            return Ok(new
            {
                rubricId = rubric.RubricId,
                rubricName = rubric.RubricName,
                createdDate = rubric.CreatedDate
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // PUT /api/rubrics/{id}/criteria/{cid}
        // Update an existing criterion
        // ─────────────────────────────────────────────────────────────────
        [HttpPut("{id}/criteria/{cid}")]
        public async Task<ActionResult> UpdateCriteria(
            int id, int cid, [FromBody] UpdateCriteriaDto request)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Check rubric exists and belongs to lecturer
            var rubric = await _context.Rubrics
                .Include(r => r.RubricCriteria)
                .FirstOrDefaultAsync(r => r.RubricId == id);

            if (rubric == null)
                return NotFound(new { message = $"Rubric {id} not found" });

            if (rubric.CreatedBy != lecturerId)
                return Forbid();

            // 2. Find the criterion
            var criteria = rubric.RubricCriteria
                .FirstOrDefault(c => c.CriteriaId == cid);

            if (criteria == null)
                return NotFound(new
                {
                    message = $"Criteria {cid} not found in Rubric {id}"
                });

            // 3. Validate MaxScore if provided
            if (request.MaxScore.HasValue && request.MaxScore <= 0)
                return BadRequest(new
                {
                    message = "MaxScore must be greater than 0"
                });

            // 4. Check duplicate name (exclude current criteria)
            if (!string.IsNullOrWhiteSpace(request.CriteriaName))
            {
                var nameExists = rubric.RubricCriteria
                    .Any(c => c.CriteriaName.ToLower() == request.CriteriaName.Trim().ToLower()
                           && c.CriteriaId != cid);

                if (nameExists)
                    return Conflict(new
                    {
                        message = $"Criteria '{request.CriteriaName}' already exists in this rubric"
                    });
            }

            // 5. Apply only provided fields
            if (!string.IsNullOrWhiteSpace(request.CriteriaName))
                criteria.CriteriaName = request.CriteriaName.Trim();

            if (request.MaxScore.HasValue)
                criteria.MaxScore = request.MaxScore.Value;

            if (request.Description != null)
                criteria.Description = request.Description.Trim();

            if (request.SortOrder.HasValue)
                criteria.SortOrder = request.SortOrder.Value;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                criteriaId = criteria.CriteriaId,
                rubricId = criteria.RubricId,
                criteriaName = criteria.CriteriaName,
                maxScore = criteria.MaxScore,
                description = criteria.Description,
                sortOrder = criteria.SortOrder
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // DELETE /api/rubrics/{id}
        // Delete rubric and all its criteria
        // ─────────────────────────────────────────────────────────────────
        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteRubric(int id)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Find rubric
            var rubric = await _context.Rubrics.FindAsync(id);

            if (rubric == null)
                return NotFound(new { message = $"Rubric {id} not found" });

            if (rubric.CreatedBy != lecturerId)
                return Forbid();

            // 2. Check if rubric is used in any session
            var usedInSession = await _context.PresentationSessions
                .AnyAsync(s => s.RubricId == id);

            if (usedInSession)
                return Conflict(new
                {
                    message = "Cannot delete rubric — it is used in an existing presentation session"
                });

            // 3. Delete rubric (criteria cascade automatically)
            _context.Rubrics.Remove(rubric);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = $"Rubric {id} and all its criteria deleted successfully"
            });
        }

        // ─────────────────────────────────────────────────────────────────
        // DELETE /api/rubrics/{id}/criteria/{cid}
        // Remove a single criterion from a rubric
        // ─────────────────────────────────────────────────────────────────
        [HttpDelete("{id}/criteria/{cid}")]
        public async Task<ActionResult> DeleteCriteria(int id, int cid)
        {
            var lecturerId = GetCurrentLecturerId();
            if (lecturerId == null)
                return Unauthorized(new { message = "Invalid token" });

            // 1. Check rubric exists and belongs to lecturer
            var rubric = await _context.Rubrics
                .Include(r => r.RubricCriteria)
                .FirstOrDefaultAsync(r => r.RubricId == id);

            if (rubric == null)
                return NotFound(new { message = $"Rubric {id} not found" });

            if (rubric.CreatedBy != lecturerId)
                return Forbid();

            // 2. Find the criterion
            var criteria = rubric.RubricCriteria
                .FirstOrDefault(c => c.CriteriaId == cid);

            if (criteria == null)
                return NotFound(new
                {
                    message = $"Criteria {cid} not found in Rubric {id}"
                });

            // 3. Prevent deleting last criterion
            if (rubric.RubricCriteria.Count == 1)
                return BadRequest(new
                {
                    message = "Cannot delete the last criterion — a rubric must have at least one"
                });

            // 4. Check if criteria has been used in any marks
            var usedInMarks = await _context.Marks
                .AnyAsync(m => m.CriteriaId == cid);

            if (usedInMarks)
                return Conflict(new
                {
                    message = "Cannot delete criterion — it has existing marks submitted against it"
                });

            // 5. Delete criterion
            _context.RubricCriteria.Remove(criteria);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = $"Criteria {cid} removed from Rubric {id} successfully"
            });
        }
    }
}
