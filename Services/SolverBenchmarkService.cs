using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ScheduleCentral.Services
{
    public sealed class SolverBenchmarkScenarioResult
    {
        public string ScenarioName { get; set; } = "";
        public int DepartmentsCount { get; set; }
        public int RoomsCount { get; set; }
        public int InstructorsCount { get; set; }
        public int SectionsCount { get; set; }
        public int AssignmentsCount { get; set; }
        public int MeetingsCreated { get; set; }
        public int AssignmentsScheduled { get; set; }
        public string SolverStatus { get; set; } = "";
        public bool Success { get; set; }
        public string? Error { get; set; }
        public double SeedDurationMs { get; set; }
        public double SolveDurationMs { get; set; }
        public double TotalPipelineDurationMs { get; set; }
        public int ConflictCount { get; set; }
        public double MemoryDeltaMb { get; set; }
    }

    public static class SolverBenchmarkRunner
    {
        private static readonly string[] DeptConfigs =
        {
            "Computer Science|CS",
            "Software Engineering|SE",
            "Information Systems|IS",
            "Electrical Engineering|EE",
            "Civil Engineering|CE",
            "Mechanical Engineering|ME"
        };

        public static async Task<List<SolverBenchmarkScenarioResult>> RunStandardSuiteAsync(CancellationToken cancellationToken = default)
        {
            var results = new List<SolverBenchmarkScenarioResult>();

            results.Add(await RunScenarioAsync(
                scenarioName: "Medium Campus (3 Depts, 12 Sections, 48 Assignments)",
                deptCount: 3,
                batchesPerDept: 2,
                sectionsPerBatch: 2,
                coursesPerSection: 4,
                roomCount: 18,
                instructorCount: 20,
                maxSolveSeconds: 20,
                cancellationToken: cancellationToken));

            results.Add(await RunScenarioAsync(
                scenarioName: "Large University (6 Depts, 36 Sections, 144 Assignments)",
                deptCount: 6,
                batchesPerDept: 3,
                sectionsPerBatch: 2,
                coursesPerSection: 4,
                roomCount: 40,
                instructorCount: 48,
                maxSolveSeconds: 30,
                cancellationToken: cancellationToken));

            return results;
        }

        public static async Task<SolverBenchmarkScenarioResult> RunScenarioAsync(
            string scenarioName,
            int deptCount,
            int batchesPerDept,
            int sectionsPerBatch,
            int coursesPerSection,
            int roomCount,
            int instructorCount,
            int maxSolveSeconds,
            CancellationToken cancellationToken = default)
        {
            var report = new SolverBenchmarkScenarioResult
            {
                ScenarioName = scenarioName,
                DepartmentsCount = deptCount,
                RoomsCount = roomCount,
                InstructorsCount = instructorCount
            };

            GC.Collect();
            GC.WaitForPendingFinalizers();
            var memBefore = GC.GetTotalMemory(true);

            using var conn = new SqliteConnection("Data Source=:memory:");
            await conn.OpenAsync(cancellationToken);

            var tenantCtx = new BenchmarkTenantContext(1);
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(conn)
                .Options;

            using var db = new ApplicationDbContext(options, httpContextAccessor: null, tenantContext: tenantCtx);
            await db.Database.EnsureCreatedAsync(cancellationToken);

            var seedSw = Stopwatch.StartNew();

            // Active academic period
            const string academicYear = "2026/2027";
            const string semester = "I";
            if (!await db.AcademicPeriods.AnyAsync(cancellationToken))
            {
                db.AcademicPeriods.Add(new AcademicPeriod
                {
                    InstitutionId = 1,
                    Name = $"{academicYear} Semester {semester}",
                    StartDate = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
                    EndDate = new DateTime(2027, 6, 30, 0, 0, 0, DateTimeKind.Utc),
                    IsActive = true
                });
                await db.SaveChangesAsync(cancellationToken);
            }

            var roomTypes = await db.RoomTypes.OrderBy(r => r.Id).ToListAsync(cancellationToken);
            var lectureRoomTypeId = roomTypes.FirstOrDefault(r => r.Name.Contains("Lecture Hall"))?.Id ?? roomTypes[0].Id;
            var labRoomTypeId = roomTypes.FirstOrDefault(r => r.Name.Contains("Lab"))?.Id ?? roomTypes[0].Id;
            var stdRoomTypeId = roomTypes.FirstOrDefault(r => r.Name.Contains("Lecture Room"))?.Id ?? roomTypes[0].Id;

            // Create realistic typed campus rooms
            var createdRooms = new List<Room>();
            for (int r = 1; r <= roomCount; r++)
            {
                var rtId = (r % 4 == 0) ? labRoomTypeId : (r % 3 == 0) ? lectureRoomTypeId : stdRoomTypeId;
                var room = new Room
                {
                    InstitutionId = 1,
                    Name = $"Bldg{(r - 1) / 10 + 1}-R{100 + r}",
                    Capacity = rtId == lectureRoomTypeId ? 120 : 45,
                    RoomTypeId = rtId
                };
                createdRooms.Add(room);
            }
            db.Rooms.AddRange(createdRooms);
            await db.SaveChangesAsync(cancellationToken);

            // Create instructors with varied Mon-Fri/Weekend availability
            var instructors = new List<ApplicationUser>();
            var availPatterns = new[]
            {
                "Mon-AM,Mon-PM,Tue-AM,Wed-AM,Wed-PM,Thu-AM,Fri-AM,Sat-AM,Sun-AM",
                "Mon-PM,Tue-AM,Tue-PM,Thu-AM,Thu-PM,Fri-PM,Mon-Night,Wed-Night,Sat-PM",
                "Mon-AM,Tue-AM,Wed-AM,Thu-PM,Fri-AM,Fri-PM,Tue-Night,Thu-Night,Sun-PM",
                "Mon-AM,Mon-PM,Tue-PM,Wed-AM,Thu-AM,Fri-AM,Fri-PM,Sat-AM,Sat-PM"
            };
            for (int i = 1; i <= instructorCount; i++)
            {
                var uid = $"bench_inst_{i:D3}";
                instructors.Add(new ApplicationUser
                {
                    Id = uid,
                    UserName = $"{uid}@bench.local",
                    NormalizedUserName = $"{uid}@bench.local".ToUpperInvariant(),
                    Email = $"{uid}@bench.local",
                    NormalizedEmail = $"{uid}@bench.local".ToUpperInvariant(),
                    FirstName = "Prof",
                    LastName = $"Faculty{i:D2}",
                    IsApproved = true,
                    InstitutionId = 1,
                    AvailableHours = 18,
                    AvailabilitySlots = availPatterns[i % availPatterns.Length]
                });
            }
            db.Users.AddRange(instructors);
            await db.SaveChangesAsync(cancellationToken);

            // Departments, courses, offerings, batches, sections, assignments
            int totalSections = 0;
            int totalAssignments = 0;
            int instCursor = 0;

            for (int d = 0; d < deptCount; d++)
            {
                var parts = DeptConfigs[d % DeptConfigs.Length].Split('|');
                var deptName = d < DeptConfigs.Length ? parts[0] : $"{parts[0]} {d + 1}";
                var deptCode = d < DeptConfigs.Length ? parts[1] : $"{parts[1]}{d + 1}";

                var dept = new Department
                {
                    InstitutionId = 1,
                    Name = deptName,
                    Code = deptCode
                };
                db.Departments.Add(dept);
                await db.SaveChangesAsync(cancellationToken);

                var deptCourses = new List<Course>();
                for (int c = 1; c <= batchesPerDept * coursesPerSection; c++)
                {
                    var isLabCourse = c % 3 == 0;
                    deptCourses.Add(new Course
                    {
                        InstitutionId = 1,
                        Code = $"{deptCode}-{100 + c * 10 + d}",
                        Name = $"{deptCode} Core Topic {c}",
                        Department = deptName,
                        CreditHours = isLabCourse ? 4 : 3,
                        LectureHours = isLabCourse ? 2 : 3,
                        LabHours = isLabCourse ? 2 : 0
                    });
                }
                db.Courses.AddRange(deptCourses);
                await db.SaveChangesAsync(cancellationToken);

                var offering = new CourseOffering
                {
                    InstitutionId = 1,
                    Department = deptName,
                    AcademicYear = academicYear,
                    Semester = semester,
                    Status = OfferingStatus.Approved
                };
                db.CourseOfferings.Add(offering);
                await db.SaveChangesAsync(cancellationToken);

                var offeringToken = $"({academicYear} Sem {semester} Off {offering.Id})";

                for (int b = 1; b <= batchesPerDept; b++)
                {
                    var isExt = (b == batchesPerDept && batchesPerDept >= 3);
                    var batchLabel = isExt ? $"Ext Batch {b}" : $"Batch {b}";

                    var ob = new CourseOfferingBatch
                    {
                        InstitutionId = 1,
                        CourseOfferingId = offering.Id,
                        YearLevel = b,
                        Semester = semester,
                        BatchName = batchLabel,
                        SectionCount = sectionsPerBatch,
                        IsExtension = isExt
                    };
                    db.CourseOfferingBatches.Add(ob);
                    await db.SaveChangesAsync(cancellationToken);

                    var sysBatch = new Batch
                    {
                        InstitutionId = 1,
                        DepartmentId = dept.Id,
                        Name = $"{deptCode} Year {b} - {batchLabel} {offeringToken}"
                    };
                    db.Batches.Add(sysBatch);
                    await db.SaveChangesAsync(cancellationToken);

                    for (int s = 1; s <= sectionsPerBatch; s++)
                    {
                        var section = new Section
                        {
                            InstitutionId = 1,
                            BatchId = sysBatch.Id,
                            Name = $"{deptCode}{b}B{s}Sec{s}",
                            IsExtension = isExt,
                            NumberOfStudents = 40
                        };
                        db.Sections.Add(section);
                        await db.SaveChangesAsync(cancellationToken);
                        totalSections++;

                        db.ScheduleGrids.Add(new ScheduleGrid
                        {
                            InstitutionId = 1,
                            SectionId = section.Id
                        });
                        await db.SaveChangesAsync(cancellationToken);

                        for (int cIdx = 0; cIdx < coursesPerSection; cIdx++)
                        {
                            var course = deptCourses[((b - 1) * coursesPerSection + cIdx) % deptCourses.Count];
                            var instructor = instructors[instCursor % instructors.Count];
                            instCursor++;

                            var os = new CourseOfferingSection
                            {
                                InstitutionId = 1,
                                CourseOfferingId = offering.Id,
                                OfferingBatchId = ob.Id,
                                CourseId = course.Id,
                                YearLevel = $"{b} Year",
                                SectionName = $"Sec-{s}",
                                ProgramType = isExt ? "Extension" : "Regular",
                                InstructorId = instructor.Id,
                                AssignedContactHours = course.LectureHours + course.LabHours
                            };
                            db.CourseOfferingSections.Add(os);
                            await db.SaveChangesAsync(cancellationToken);

                            db.SectionRoomRequirements.Add(new SectionRoomRequirement
                            {
                                InstitutionId = 1,
                                CourseOfferingSectionId = os.Id,
                                RoomTypeId = course.LabHours > 0 ? labRoomTypeId : stdRoomTypeId
                            });

                            db.SemesterAssignments.Add(new SemesterCourseAssignment
                            {
                                InstitutionId = 1,
                                SectionId = section.Id,
                                CourseId = course.Id,
                                InstructorId = instructor.Id,
                                AcademicYear = academicYear,
                                Semester = semester,
                                Status = "Draft"
                            });
                            await db.SaveChangesAsync(cancellationToken);
                            totalAssignments++;
                        }
                    }
                }
            }

            seedSw.Stop();
            report.SeedDurationMs = seedSw.Elapsed.TotalMilliseconds;
            report.SectionsCount = totalSections;
            report.AssignmentsCount = totalAssignments;

            // Execute the real solver service against the populated dataset
            var solver = new ScheduleSolverService(db);
            var runResult = await solver.GenerateAndSaveForActiveTermAsync("bench_runner", maxSolveSeconds: maxSolveSeconds, cancellationToken: cancellationToken);

            report.Success = runResult.Success;
            report.Error = runResult.Error;
            report.MeetingsCreated = runResult.MeetingsCreated;
            report.AssignmentsScheduled = runResult.AssignmentsScheduled;
            report.SolverStatus = runResult.SolverStatus;
            report.SolveDurationMs = runResult.SolveDurationMs;
            report.TotalPipelineDurationMs = runResult.TotalDurationMs;

            if (runResult.Success && runResult.PublicationId.HasValue)
            {
                var meetings = await db.ScheduleMeetings
                    .AsNoTracking()
                    .Include(m => m.ScheduleGrid)
                    .Where(m => m.SchedulePublicationId == runResult.PublicationId.Value)
                    .ToListAsync(cancellationToken);

                report.ConflictCount = CountConflicts(meetings);
            }

            var memAfter = GC.GetTotalMemory(false);
            report.MemoryDeltaMb = Math.Round((memAfter - memBefore) / (1024.0 * 1024.0), 2);

            return report;
        }

        private static int CountConflicts(List<ScheduleMeeting> meetings)
        {
            int conflicts = 0;
            for (int i = 0; i < meetings.Count; i++)
            {
                var a = meetings[i];
                for (int j = i + 1; j < meetings.Count; j++)
                {
                    var b = meetings[j];
                    if (a.DayOfWeek != b.DayOfWeek) continue;

                    var aEnd = a.SlotStart + a.SlotLength;
                    var bEnd = b.SlotStart + b.SlotLength;
                    var overlaps = a.SlotStart < bEnd && b.SlotStart < aEnd;
                    if (!overlaps) continue;

                    var sameSection = a.ScheduleGrid.SectionId == b.ScheduleGrid.SectionId;
                    var sameRoom = a.RoomId.HasValue && b.RoomId.HasValue && a.RoomId.Value == b.RoomId.Value;
                    var sameInstructor = !string.IsNullOrWhiteSpace(a.InstructorId)
                        && !string.IsNullOrWhiteSpace(b.InstructorId)
                        && string.Equals(a.InstructorId, b.InstructorId, StringComparison.OrdinalIgnoreCase);

                    if (sameSection || sameRoom || sameInstructor)
                        conflicts++;
                }
            }
            return conflicts;
        }

        private sealed class BenchmarkTenantContext : ITenantContext
        {
            public BenchmarkTenantContext(int institutionId)
            {
                BackgroundInstitutionId = institutionId;
            }

            public int? CurrentInstitutionId => BackgroundInstitutionId;
            public string? CurrentInstitutionCode => "BENCH";
            public string? CurrentInstitutionName => "Benchmark University";
            public bool IsDemoMode => false;
            public bool BypassTenantFilter { get; set; }
            public int? BackgroundInstitutionId { get; set; }

            public void SetWorkspaceSession(Institution institution) { }
            public void ClearWorkspaceSession() { }
        }
    }
}
