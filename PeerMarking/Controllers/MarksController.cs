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
    [Route("api")]
    public class MarksController : ControllerBase
    {
        private readonly PeerMarkingDbContext _context;

        public MarksController(PeerMarkingDbContext context)
        {
            _context = context;
        }

        // ============================================================
        // POST /api/marks
        // Submit marks - Student Marker or Lecturer
        // ============================================================

        [HttpPost("marks")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> SubmitMarks([FromBody] SubmitMarksRequest request)
        {
            if (request.Marks == null || !request.Marks.Any())
            {
                return BadRequest(new
                {
                    message = "No marks submitted."
                });
            }

            string markerType;
            int markedBy;

            // --------------------------------------------------------
            // Validate Session
            // --------------------------------------------------------

            var session = await _context.PresentationSessions
                .Include(s => s.Rubric)
                    .ThenInclude(r => r.RubricCriteria)
                .FirstOrDefaultAsync(s => s.SessionId == request.SessionId);

            if (session == null)
            {
                return NotFound(new
                {
                    message = "Presentation session not found."
                });
            }

            // --------------------------------------------------------
            // Student Marker Validation
            // --------------------------------------------------------

            if (IsMarkerToken())
            {
                markerType = "Student";
                markedBy = GetCurrentMarkerId();

                var selectedMarker = await _context.SelectedMarkers
                    .FirstOrDefaultAsync(m =>
                        m.MarkerId == markedBy &&
                        m.SessionId == request.SessionId);

                if (selectedMarker == null)
                {
                    return Forbid();
                }

                // Marker cannot evaluate themselves
                if (selectedMarker.StudentId == request.StudentId)
                {
                    return BadRequest(new
                    {
                        message = "Marker cannot evaluate their own presentation."
                    });
                }
            }

            // --------------------------------------------------------
            // Lecturer Validation
            // --------------------------------------------------------

            else if (IsLecturerToken())
            {
                markerType = "Lecturer";
                markedBy = GetCurrentLecturerId();

                if (session.LecturerId != markedBy)
                {
                    return Forbid();
                }
            }
            else
            {
                return Forbid();
            }

            // --------------------------------------------------------
            // Validate Student belongs to session batch
            // --------------------------------------------------------

            var student = await _context.Students
                .FirstOrDefaultAsync(s =>
                    s.StudentId == request.StudentId &&
                    s.BatchId == session.BatchId);

            if (student == null)
            {
                return BadRequest(new
                {
                    message = "Student is not part of this presentation session."
                });
            }

            // --------------------------------------------------------
            // Validate rubric completeness
            // --------------------------------------------------------

            var rubricCriteria = session.Rubric.RubricCriteria
                .OrderBy(c => c.SortOrder)
                .ToList();

            if (request.Marks.Count != rubricCriteria.Count)
            {
                return BadRequest(new
                {
                    message = "All rubric criteria must be submitted."
                });
            }

            // Duplicate criteria in request

            if (request.Marks
                .GroupBy(x => x.CriteriaId)
                .Any(g => g.Count() > 1))
            {
                return BadRequest(new
                {
                    message = "Duplicate criteria found in request."
                });
            }

            // --------------------------------------------------------
            // Validate every mark
            // --------------------------------------------------------

            foreach (var item in request.Marks)
            {
                var criterion = rubricCriteria
                    .FirstOrDefault(c => c.CriteriaId == item.CriteriaId);

                if (criterion == null)
                {
                    return BadRequest(new
                    {
                        message = $"Criteria {item.CriteriaId} does not belong to this rubric."
                    });
                }

                if (item.Score < 0 || item.Score > criterion.MaxScore)
                {
                    return BadRequest(new
                    {
                        message = $"Score for '{criterion.CriteriaName}' must be between 0 and {criterion.MaxScore}."
                    });
                }
            }

            // --------------------------------------------------------
            // Duplicate submission check
            // --------------------------------------------------------

            var alreadySubmitted = await _context.Marks.AnyAsync(m =>
                m.SessionId == request.SessionId &&
                m.StudentId == request.StudentId &&
                m.MarkedBy == markedBy &&
                m.MarkerType == markerType);

            if (alreadySubmitted)
            {
                return Conflict(new
                {
                    message = "Marks have already been submitted for this student."
                });
            }

            // --------------------------------------------------------
            // Save using transaction
            // --------------------------------------------------------

            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                foreach (var item in request.Marks)
                {
                    _context.Marks.Add(new Mark
                    {
                        SessionId = request.SessionId,
                        StudentId = request.StudentId,
                        CriteriaId = item.CriteriaId,
                        Score = item.Score,
                        Comments = item.Comments,
                        MarkerType = markerType,
                        MarkedBy = markedBy,
                        SubmittedAt = DateTime.UtcNow
                    });
                }

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Marks submitted successfully.",
                    studentId = request.StudentId,
                    submittedCriteria = request.Marks.Count,
                    markerType = markerType
                });
            }
            catch
            {
                await transaction.RollbackAsync();

                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    message = "An error occurred while saving marks."
                });
            }
        }



        // ============================================================
        // GET:
        // /api/sessions/{id}/marks
        //
        // Get all marks for a session
        // ============================================================

        [HttpGet("sessions/{id}/marks")]
        [Authorize]
        public async Task<IActionResult> GetSessionMarks(int id)
        {

            var marks =
                await _context.Marks
                .Where(x => x.SessionId == id)
                .Include(x => x.Criteria)
                .ToListAsync();



            var result = marks.Select(x => new
            {
                markId = x.MarkId,

                studentId = x.StudentId,

                criteriaId = x.CriteriaId,

                criteriaName = x.Criteria.CriteriaName,

                score = x.Score,

                comments = x.Comments,

                markerType = x.MarkerType,

                markedBy = x.MarkedBy,

                submittedAt = x.SubmittedAt

            });


            return Ok(result);
        }





        // ============================================================
        // GET:
        // /api/sessions/{id}/marks/summary
        //
        // Average score per criteria
        // ============================================================

        [HttpGet("sessions/{id}/marks/summary")]
        [Authorize]
        public async Task<IActionResult> GetSummary(int id)
        {

            var summary =
                await _context.Marks
                .Where(x => x.SessionId == id)
                .Include(x => x.Criteria)
                .GroupBy(x => new
                {
                    x.StudentId,
                    x.CriteriaId,
                    x.Criteria.CriteriaName
                })
                .Select(g => new
                {

                    studentId = g.Key.StudentId,

                    criteriaId = g.Key.CriteriaId,

                    criteriaName = g.Key.CriteriaName,


                    studentMarkerAverage =
                        g.Where(x => x.MarkerType == "Student")
                        .Average(x => (decimal?)x.Score),


                    lecturerScore =
                        g.Where(x => x.MarkerType == "Lecturer")
                        .Select(x => (decimal?)x.Score)
                        .FirstOrDefault(),


                    totalMarks = g.Count()

                })
                .ToListAsync();


            return Ok(summary);
        }





        // ============================================================
        // PUT:
        // /api/marks/{id}
        //
        // Update submitted mark
        // ============================================================

        [HttpPut("marks/{id}")]
        [Authorize]
        public async Task<IActionResult> UpdateMark(
            int id,
            UpdateMarkRequest request)
        {

            var mark =
                await _context.Marks
                .FirstOrDefaultAsync(x => x.MarkId == id);



            if (mark == null)
            {
                return NotFound();
            }



            // Only owner can update

            if (IsMarkerToken())
            {
                if (mark.MarkedBy != GetCurrentMarkerId())
                    return Forbid();
            }


            else if (IsLecturerToken())
            {
                if (mark.MarkedBy != GetCurrentLecturerId())
                    return Forbid();
            }



            var criteria =
                await _context.RubricCriteria
                .FirstAsync(x =>
                    x.CriteriaId == mark.CriteriaId);



            if (request.Score < 0 ||
               request.Score > criteria.MaxScore)
            {
                return BadRequest(new
                {
                    message = "Invalid score"
                });
            }



            mark.Score = request.Score;

            mark.Comments = request.Comments;

            mark.SubmittedAt = DateTime.UtcNow;



            await _context.SaveChangesAsync();



            return Ok(new
            {
                message = "Mark updated successfully"
            });
        }






        // ============================================================
        // Helper Methods
        // ============================================================


        private bool IsMarkerToken()
        {
            return User.FindFirstValue(
                ClaimTypes.Role) == "Marker";
        }



        private bool IsLecturerToken()
        {
            return User.FindFirstValue(
                ClaimTypes.Role) == "Lecturer";
        }



        private int GetCurrentMarkerId()
        {
            return int.Parse(
                User.FindFirstValue("markerId")!
            );
        }



        private int GetCurrentLecturerId()
        {
            return int.Parse(
                User.FindFirstValue(
                    ClaimTypes.NameIdentifier)!
            );
        }
    }
}
