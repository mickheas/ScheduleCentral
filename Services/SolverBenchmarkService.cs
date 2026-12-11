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

        public List<BenchmarkDepartmentDto> Departments { get; set; } = new();
        public List<BenchmarkSectionDto> Sections { get; set; } = new();
        public List<BenchmarkMeetingDto> Meetings { get; set; } = new();
        public List<BenchmarkRoomDto> Rooms { get; set; } = new();
        public List<BenchmarkInstructorDto> Instructors { get; set; } = new();
    }

    public sealed class BenchmarkDepartmentDto
    {
        public string Name { get; set; } = "";
        public string Code { get; set; } = "";
        public int SectionsCount { get; set; }
        public int MeetingsCount { get; set; }
    }

    public sealed class BenchmarkSectionDto
    {
        public int SectionId { get; set; }
        public string SectionName { get; set; } = "";
        public string BatchName { get; set; } = "";
        public string Department { get; set; } = "";
        public bool IsExtension { get; set; }
        public int MeetingsCount { get; set; }
    }

    public sealed class BenchmarkMeetingDto
    {
        public int SectionId { get; set; }
        public string SectionName { get; set; } = "";
        public string Department { get; set; } = "";
        public bool IsExtension { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string RoomType { get; set; } = "";
        public string InstructorName { get; set; } = "";
        public int DayOfWeek { get; set; }
        public int SlotStart { get; set; }
        public int SlotLength { get; set; }
    }

    public sealed class BenchmarkRoomDto
    {
        public string RoomName { get; set; } = "";
        public string RoomType { get; set; } = "";
        public int Capacity { get; set; }
        public int MeetingsHosted { get; set; }
        public int SlotHoursUsed { get; set; }
    }

    public sealed class BenchmarkInstructorDto
    {
        public string FullName { get; set; } = "";
        public int AvailableHours { get; set; }
        public string AvailabilitySlots { get; set; } = "";
        public int AssignedHours { get; set; }
        public int MeetingsCount { get; set; }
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

        private static readonly string[] AvailPatterns =
        {
            "Mon-AM,Mon-PM,Tue-AM,Wed-AM,Wed-PM,Thu-AM,Fri-AM,Sat-AM,Sun-AM",
            "Mon-PM,Tue-AM,Tue-PM,Thu-AM,Thu-PM,Fri-PM,Mon-Night,Wed-Night,Sat-PM",
            "Mon-AM,Tue-AM,Wed-AM,Thu-PM,Fri-AM,Fri-PM,Tue-Night,Thu-Night,Sun-PM",
            "Mon-AM,Mon-PM,Tue-PM,Wed-AM,Thu-AM,Fri-AM,Fri-PM,Sat-AM,Sat-PM"
        };

        public static async Task<List<SolverBenchmarkScenarioResult>> RunStandardSuiteAsync(CancellationToken cancellationToken = default)
        {
            var results = new List<SolverBenchmarkScenarioResult>
            {
                await RunMediumScenarioAsync(cancellationToken),
                await RunScenarioAsync(
                    scenarioName: "Large University (6 Depts, 36 Sections, 144 Assignments)",
                    deptCount: 6,
                    batchesPerDept: 3,
                    sectionsPerBatch: 2,
                    coursesPerSection: 4,
                    roomCount: 40,
                    instructorCount: 48,
                    maxSolveSeconds: 30,
                    cancellationToken: cancellationToken)
            };

            return results;
        }

        public static Task<SolverBenchmarkScenarioResult> RunMediumScenarioAsync(CancellationToken cancellationToken = default)
            => RunScenarioAsync(
                scenarioName: "Medium Campus (3 Depts, 12 Sections, 48 Assignments)",
                deptCount: 3,
                batchesPerDept: 2,
                sectionsPerBatch: 2,
                coursesPerSection: 4,
                roomCount: 18,
                instructorCount: 20,
                maxSolveSeconds: 20,
                cancellationToken: cancellationToken);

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
            var seeded = await SeedScenarioDatasetAsync(
                db: db,
                institutionId: 1,
                deptCount: deptCount,
                batchesPerDept: batchesPerDept,
                sectionsPerBatch: sectionsPerBatch,
                coursesPerSection: coursesPerSection,
                roomCount: roomCount,
                instructorCount: instructorCount,
                instructorIdPrefix: "bench_inst",
                cancellationToken: cancellationToken);
            seedSw.Stop();

            report.SeedDurationMs = seedSw.Elapsed.TotalMilliseconds;
            report.SectionsCount = seeded.TotalSections;
            report.AssignmentsCount = seeded.TotalAssignments;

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
                await PopulateReportDetailsAsync(db, runResult.PublicationId.Value, seeded, report, cancellationToken);
            }

            var memAfter = GC.GetTotalMemory(false);
            report.MemoryDeltaMb = Math.Round((memAfter - memBefore) / (1024.0 * 1024.0), 2);

            return report;
        }

        /// <summary>
        /// Replaces academic scheduling data inside an existing Demo Mode database context with the Medium Campus dataset
        /// (3 departments, 12 sections, 48 assignments, 18 rooms, 20 instructors) and runs the solver to save a draft publication.
        /// Preserves demo user accounts and roles so all Demo Mode role switches continue to work seamlessly.
        /// </summary>
        public static async Task<ScheduleRunResult> SeedAndSolveMediumDemoAsync(
            ApplicationDbContext db,
            int institutionId,
            string generatedByUserId,
            CancellationToken cancellationToken = default)
        {
            // Clear existing scheduling/academic entities inside this Demo SQLite database while preserving Demo accounts
            db.AuditLogs.RemoveRange(await db.AuditLogs.ToListAsync(cancellationToken));
            db.ScheduleChangeLogs.RemoveRange(await db.ScheduleChangeLogs.ToListAsync(cancellationToken));
            db.ScheduleSwapRequests.RemoveRange(await db.ScheduleSwapRequests.ToListAsync(cancellationToken));
            db.ScheduleMeetings.RemoveRange(await db.ScheduleMeetings.ToListAsync(cancellationToken));
            db.SchedulePublications.RemoveRange(await db.SchedulePublications.ToListAsync(cancellationToken));
            db.ScheduleGrids.RemoveRange(await db.ScheduleGrids.ToListAsync(cancellationToken));
            db.SemesterAssignments.RemoveRange(await db.SemesterAssignments.ToListAsync(cancellationToken));
            db.SectionRoomRequirements.RemoveRange(await db.SectionRoomRequirements.ToListAsync(cancellationToken));
            db.CourseOfferingSectionInstructors.RemoveRange(await db.CourseOfferingSectionInstructors.ToListAsync(cancellationToken));
            db.CourseOfferingSections.RemoveRange(await db.CourseOfferingSections.ToListAsync(cancellationToken));
            db.CourseOfferingBatches.RemoveRange(await db.CourseOfferingBatches.ToListAsync(cancellationToken));
            db.CourseOfferingYearLevels.RemoveRange(await db.CourseOfferingYearLevels.ToListAsync(cancellationToken));
            db.CourseOfferings.RemoveRange(await db.CourseOfferings.ToListAsync(cancellationToken));
            db.Sections.RemoveRange(await db.Sections.ToListAsync(cancellationToken));
            db.Batches.RemoveRange(await db.Batches.ToListAsync(cancellationToken));
            db.YearBatches.RemoveRange(await db.YearBatches.ToListAsync(cancellationToken));
            db.YearLevels.RemoveRange(await db.YearLevels.ToListAsync(cancellationToken));
            db.Courses.RemoveRange(await db.Courses.ToListAsync(cancellationToken));
            db.Rooms.RemoveRange(await db.Rooms.ToListAsync(cancellationToken));
            db.Departments.RemoveRange(await db.Departments.ToListAsync(cancellationToken));
            db.AcademicPeriods.RemoveRange(await db.AcademicPeriods.ToListAsync(cancellationToken));

            var previousBenchUsers = await db.Users
                .Where(u => u.Id.StartsWith("demo_bench_inst_"))
                .ToListAsync(cancellationToken);
            if (previousBenchUsers.Count > 0)
            {
                db.Users.RemoveRange(previousBenchUsers);
            }
            await db.SaveChangesAsync(cancellationToken);

            // Include the built-in Demo Instructor user so Instructor Demo Mode sees real classes right away!
            var demoInstructor = await db.Users.FirstOrDefaultAsync(u => u.Id == "demo_instructor_id", cancellationToken);
            var existingInstructors = demoInstructor != null ? new List<ApplicationUser> { demoInstructor } : null;

            await SeedScenarioDatasetAsync(
                db: db,
                institutionId: institutionId,
                deptCount: 3,
                batchesPerDept: 2,
                sectionsPerBatch: 2,
                coursesPerSection: 4,
                roomCount: 18,
                instructorCount: 20,
                instructorIdPrefix: "demo_bench_inst",
                existingInstructors: existingInstructors,
                cancellationToken: cancellationToken);

            var solver = new ScheduleSolverService(db);
            return await solver.GenerateAndSaveForActiveTermAsync(
                string.IsNullOrWhiteSpace(generatedByUserId) ? "demo_po_id" : generatedByUserId,
                maxSolveSeconds: 20,
                cancellationToken: cancellationToken);
        }

        private sealed record SeededScenarioSummary(
            int TotalSections,
            int TotalAssignments,
            List<Department> Departments,
            List<Room> Rooms,
            List<RoomType> RoomTypes,
            List<ApplicationUser> Instructors,
            List<Section> Sections);

        private static async Task<SeededScenarioSummary> SeedScenarioDatasetAsync(
            ApplicationDbContext db,
            int institutionId,
            int deptCount,
            int batchesPerDept,
            int sectionsPerBatch,
            int coursesPerSection,
            int roomCount,
            int instructorCount,
            string instructorIdPrefix,
            List<ApplicationUser>? existingInstructors = null,
            CancellationToken cancellationToken = default)
        {
            const string academicYear = "2026/2027";
            const string semester = "I";

            if (!await db.AcademicPeriods.AnyAsync(cancellationToken))
            {
                db.AcademicPeriods.Add(new AcademicPeriod
                {
                    InstitutionId = institutionId,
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

            var createdRooms = new List<Room>();
            for (int r = 1; r <= roomCount; r++)
            {
                var rtId = (r % 4 == 0) ? labRoomTypeId : (r % 3 == 0) ? lectureRoomTypeId : stdRoomTypeId;
                createdRooms.Add(new Room
                {
                    InstitutionId = institutionId,
                    Name = $"Bldg{(r - 1) / 10 + 1}-R{100 + r}",
                    Capacity = rtId == lectureRoomTypeId ? 120 : 45,
                    RoomTypeId = rtId
                });
            }
            db.Rooms.AddRange(createdRooms);
            await db.SaveChangesAsync(cancellationToken);

            var instructors = new List<ApplicationUser>();
            if (existingInstructors != null)
                instructors.AddRange(existingInstructors);

            var toCreate = Math.Max(0, instructorCount - instructors.Count);
            for (int i = 1; i <= toCreate; i++)
            {
                var uid = $"{instructorIdPrefix}_{i:D3}";
                instructors.Add(new ApplicationUser
                {
                    Id = uid,
                    UserName = $"{uid}@bench.local",
                    NormalizedUserName = $"{uid}@bench.local".ToUpperInvariant(),
                    Email = $"{uid}@bench.local",
                    NormalizedEmail = $"{uid}@bench.local".ToUpperInvariant(),
                    FirstName = "Prof.",
                    LastName = $"Faculty {i:D2}",
                    IsApproved = true,
                    InstitutionId = institutionId,
                    AvailableHours = 18,
                    AvailabilitySlots = AvailPatterns[i % AvailPatterns.Length]
                });
            }

            var newUsers = instructors.Where(u => u.Id.StartsWith(instructorIdPrefix + "_", StringComparison.Ordinal)).ToList();
            if (newUsers.Count > 0)
            {
                db.Users.AddRange(newUsers);
                await db.SaveChangesAsync(cancellationToken);
            }

            var createdDepartments = new List<Department>();
            var createdSections = new List<Section>();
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
                    InstitutionId = institutionId,
                    Name = deptName,
                    Code = deptCode
                };
                db.Departments.Add(dept);
                await db.SaveChangesAsync(cancellationToken);
                createdDepartments.Add(dept);

                var deptCourses = new List<Course>();
                for (int c = 1; c <= batchesPerDept * coursesPerSection; c++)
                {
                    var isLabCourse = c % 3 == 0;
                    deptCourses.Add(new Course
                    {
                        InstitutionId = institutionId,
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
                    InstitutionId = institutionId,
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
                        InstitutionId = institutionId,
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
                        InstitutionId = institutionId,
                        DepartmentId = dept.Id,
                        Name = $"{deptCode} Year {b} - {batchLabel} {offeringToken}"
                    };
                    db.Batches.Add(sysBatch);
                    await db.SaveChangesAsync(cancellationToken);

                    for (int s = 1; s <= sectionsPerBatch; s++)
                    {
                        var section = new Section
                        {
                            InstitutionId = institutionId,
                            BatchId = sysBatch.Id,
                            Name = $"{deptCode}{b}B{s}Sec{s}",
                            IsExtension = isExt,
                            NumberOfStudents = 40
                        };
                        db.Sections.Add(section);
                        await db.SaveChangesAsync(cancellationToken);
                        createdSections.Add(section);
                        totalSections++;

                        db.ScheduleGrids.Add(new ScheduleGrid
                        {
                            InstitutionId = institutionId,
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
                                InstitutionId = institutionId,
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
                                InstitutionId = institutionId,
                                CourseOfferingSectionId = os.Id,
                                RoomTypeId = course.LabHours > 0 ? labRoomTypeId : stdRoomTypeId
                            });

                            db.SemesterAssignments.Add(new SemesterCourseAssignment
                            {
                                InstitutionId = institutionId,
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

            return new SeededScenarioSummary(
                totalSections,
                totalAssignments,
                createdDepartments,
                createdRooms,
                roomTypes,
                instructors,
                createdSections);
        }

        private static async Task PopulateReportDetailsAsync(
            ApplicationDbContext db,
            int publicationId,
            SeededScenarioSummary seeded,
            SolverBenchmarkScenarioResult report,
            CancellationToken cancellationToken)
        {
            var meetings = await db.ScheduleMeetings
                .AsNoTracking()
                .Include(m => m.Course)
                .Include(m => m.Room)
                    .ThenInclude(r => r!.RoomType)
                .Include(m => m.Instructor)
                .Include(m => m.ScheduleGrid)
                    .ThenInclude(g => g.Section)
                        .ThenInclude(s => s.Batch)
                            .ThenInclude(b => b.Department)
                .Where(m => m.SchedulePublicationId == publicationId)
                .OrderBy(m => m.ScheduleGrid.SectionId)
                .ThenBy(m => m.DayOfWeek)
                .ThenBy(m => m.SlotStart)
                .ToListAsync(cancellationToken);

            report.ConflictCount = CountConflicts(meetings);

            var meetingsBySection = meetings
                .GroupBy(m => m.ScheduleGrid.SectionId)
                .ToDictionary(g => g.Key, g => g.Count());

            var meetingsByDept = meetings
                .GroupBy(m => m.ScheduleGrid.Section.Batch.Department.Name)
                .ToDictionary(g => g.Key, g => g.Count());

            var sectionsByDept = seeded.Sections
                .GroupBy(s => s.Batch.Department.Name)
                .ToDictionary(g => g.Key, g => g.Count());

            report.Departments = seeded.Departments
                .Select(d => new BenchmarkDepartmentDto
                {
                    Name = d.Name,
                    Code = d.Code,
                    SectionsCount = sectionsByDept.TryGetValue(d.Name, out var sc) ? sc : 0,
                    MeetingsCount = meetingsByDept.TryGetValue(d.Name, out var mc) ? mc : 0
                })
                .ToList();

            report.Sections = seeded.Sections
                .Select(s => new BenchmarkSectionDto
                {
                    SectionId = s.Id,
                    SectionName = s.Name,
                    BatchName = s.Batch.Name,
                    Department = s.Batch.Department.Name,
                    IsExtension = s.IsExtension,
                    MeetingsCount = meetingsBySection.TryGetValue(s.Id, out var mc) ? mc : 0
                })
                .OrderBy(s => s.Department)
                .ThenBy(s => s.SectionName)
                .ToList();

            report.Meetings = meetings
                .Select(m => new BenchmarkMeetingDto
                {
                    SectionId = m.ScheduleGrid.SectionId,
                    SectionName = m.ScheduleGrid.Section.Name,
                    Department = m.ScheduleGrid.Section.Batch.Department.Name,
                    IsExtension = m.ScheduleGrid.Section.IsExtension,
                    CourseCode = m.Course?.Code ?? "",
                    CourseName = m.Course?.Name ?? "",
                    RoomName = m.Room?.Name ?? "Unassigned",
                    RoomType = m.Room?.RoomType?.Name ?? "",
                    InstructorName = m.Instructor != null ? $"{m.Instructor.FirstName} {m.Instructor.LastName}".Trim() : "Unassigned",
                    DayOfWeek = m.DayOfWeek,
                    SlotStart = m.SlotStart,
                    SlotLength = m.SlotLength
                })
                .ToList();

            var roomTypeNames = seeded.RoomTypes.ToDictionary(rt => rt.Id, rt => rt.Name);
            var meetingsByRoom = meetings
                .Where(m => m.RoomId.HasValue)
                .GroupBy(m => m.RoomId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            report.Rooms = seeded.Rooms
                .Select(r =>
                {
                    var list = meetingsByRoom.TryGetValue(r.Id, out var rm) ? rm : new List<ScheduleMeeting>();
                    return new BenchmarkRoomDto
                    {
                        RoomName = r.Name,
                        RoomType = roomTypeNames.TryGetValue(r.RoomTypeId, out var rtn) ? rtn : "Standard",
                        Capacity = r.Capacity,
                        MeetingsHosted = list.Count,
                        SlotHoursUsed = list.Sum(m => m.SlotLength)
                    };
                })
                .OrderByDescending(r => r.SlotHoursUsed)
                .ThenBy(r => r.RoomName)
                .ToList();

            var meetingsByInstructor = meetings
                .Where(m => !string.IsNullOrWhiteSpace(m.InstructorId))
                .GroupBy(m => m.InstructorId!)
                .ToDictionary(g => g.Key, g => g.ToList());

            report.Instructors = seeded.Instructors
                .Select(u =>
                {
                    var list = meetingsByInstructor.TryGetValue(u.Id, out var im) ? im : new List<ScheduleMeeting>();
                    return new BenchmarkInstructorDto
                    {
                        FullName = $"{u.FirstName} {u.LastName}".Trim(),
                        AvailableHours = u.AvailableHours,
                        AvailabilitySlots = u.AvailabilitySlots ?? "",
                        AssignedHours = list.Sum(m => m.SlotLength),
                        MeetingsCount = list.Count
                    };
                })
                .OrderByDescending(i => i.AssignedHours)
                .ThenBy(i => i.FullName)
                .ToList();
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
