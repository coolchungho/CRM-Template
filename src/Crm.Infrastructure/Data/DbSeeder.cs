using System.Text.Json;
using Crm.Infrastructure.Entities;
using Crm.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Infrastructure.Data;

public static class DbSeeder
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static async Task SeedAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        await context.Database.MigrateAsync();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<CrmUser>>();

        foreach (var role in new[] { "Admin", "CaseManager", "Doctor", "ReadOnly" })
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        if (!context.DiseasePrograms.Any())
        {
            var defaultClose = JsonSerializer.Serialize(new[]
            {
                new { code = "GOALS_MET", label = "達成照護目標" },
                new { code = "TRANSFER", label = "轉介其他單位" },
                new { code = "OTHER", label = "其他" }
            }, JsonOpts);

            var defaultReject = JsonSerializer.Serialize(new[]
            {
                new { code = "NOT_CRITERIA", label = "不符合收案條件" },
                new { code = "REFUSE", label = "病人拒絕" },
                new { code = "OTHER", label = "其他" }
            }, JsonOpts);

            var milestones = JsonSerializer.Serialize(new[]
            {
                new { key = "PRE_DISCHARGE", label = "出院前", order = 1 },
                new { key = "D30", label = "出院30天", order = 2 },
                new { key = "D90", label = "出院90天", order = 3 }
            }, JsonOpts);

            var programs = new[]
            {
                new DiseaseProgram { Name = "疼痛照護", Code = "PAIN_CARE", CloseReasonOptionsJson = defaultClose, RejectReasonOptionsJson = defaultReject, FollowUpMilestonesJson = milestones },
                new DiseaseProgram { Name = "關節置換", Code = "JOINT_REPLACEMENT", CloseReasonOptionsJson = defaultClose, RejectReasonOptionsJson = defaultReject, FollowUpMilestonesJson = milestones },
                new DiseaseProgram { Name = "創傷性腦損傷", Code = "TBI", CloseReasonOptionsJson = defaultClose, RejectReasonOptionsJson = defaultReject, FollowUpMilestonesJson = milestones },
                new DiseaseProgram { Name = "失智症", Code = "DEMENTIA", CloseReasonOptionsJson = defaultClose, RejectReasonOptionsJson = defaultReject, FollowUpMilestonesJson = milestones }
            };

            context.DiseasePrograms.AddRange(programs);
            await context.SaveChangesAsync();
        }

        if (!await userManager.Users.AnyAsync())
        {
            var admin = new CrmUser
            {
                UserName = "admin@local",
                Email = "admin@local",
                EmailConfirmed = true,
                DisplayName = "系統管理員"
            };
            var r = await userManager.CreateAsync(admin, "Admin123!");
            if (r.Succeeded)
                await userManager.AddToRoleAsync(admin, "Admin");

            var cm = new CrmUser
            {
                UserName = "cm@local",
                Email = "cm@local",
                EmailConfirmed = true,
                DisplayName = "個管師示範"
            };
            await userManager.CreateAsync(cm, "Cm123!");
            await userManager.AddToRoleAsync(cm, "CaseManager");

            var doc = new CrmUser
            {
                UserName = "doc@local",
                Email = "doc@local",
                EmailConfirmed = true,
                DisplayName = "醫師示範"
            };
            await userManager.CreateAsync(doc, "Doc123!");
            await userManager.AddToRoleAsync(doc, "Doctor");

            var ro = new CrmUser
            {
                UserName = "readonly@local",
                Email = "readonly@local",
                EmailConfirmed = true,
                DisplayName = "唯讀示範"
            };
            await userManager.CreateAsync(ro, "Read123!");
            await userManager.AddToRoleAsync(ro, "ReadOnly");
        }

        await SeedDemoCasesAsync(context);
        await EnsureProgramIntakeMetadataAsync(context);
    }

    /// <summary>
    /// 於 DiseaseProgram.Metadata 寫入收案條件（JSON：<c>clinicalCriteria</c> 臨床符合、<c>programCriteria</c> 專案收案）。
    /// 舊版僅含 <c>intakeCriteria</c> 時，遷移為臨床條件並補上專案條件。
    /// </summary>
    private static async Task EnsureProgramIntakeMetadataAsync(CrmDbContext context)
    {
        var byCode = new Dictionary<string, object>
        {
            ["PAIN_CARE"] = new
            {
                clinicalCriteria = new[]
                {
                    new { code = "ICD", text = "診斷符合計畫定義之慢性疼痛相關 ICD（如 G89.2、G89.29 等）" },
                    new { code = "REF", text = "由主治醫師或疼痛團隊同意納入照護" },
                    new { code = "EXCL", text = "無重大禁忌或需排除之臨床狀況（依院內規範）" }
                },
                programCriteria = new[]
                {
                    new { code = "CERT", text = "納入疾病認證／追蹤計畫之收案期間內提出申請" },
                    new { code = "DOC", text = "完成計畫要求之評估表單與指標上傳（細部依認證版本）" },
                    new { code = "CM", text = "同意由個管師進行電訪／面訪追蹤" }
                }
            },
            ["JOINT_REPLACEMENT"] = new
            {
                clinicalCriteria = new[]
                {
                    new { code = "OP", text = "近期接受膝關節或髖關節置換術，並有術後追蹤需求" },
                    new { code = "STAB", text = "生命徵象與傷口狀況穩定，可接受個案追蹤" }
                },
                programCriteria = new[]
                {
                    new { code = "WIN", text = "符合專案公告之收案起迄與術別範圍" },
                    new { code = "VISIT", text = "依計畫完成出院後 30／90 日等里程碑訪視" }
                }
            },
            ["TBI"] = new
            {
                clinicalCriteria = new[]
                {
                    new { code = "DX", text = "急診或住院診斷為創傷性腦損傷（S06.x）" },
                    new { code = "FUNC", text = "需神經心理、功能或復健追蹤評估" }
                },
                programCriteria = new[]
                {
                    new { code = "PATH", text = "依專案定義之嚴重度或轉介路徑收案" },
                    new { code = "FOLLOW", text = "同意依計畫完成急性後期追蹤時程" }
                }
            },
            ["DEMENTIA"] = new
            {
                clinicalCriteria = new[]
                {
                    new { code = "ICD", text = "診斷符合失智症相關 ICD（如 G30.x、F03 等）" },
                    new { code = "CG", text = "主要照顧者可聯繫並參與照護討論" }
                },
                programCriteria = new[]
                {
                    new { code = "REG", text = "完成社區／認證計畫規定之收案表與同意書" },
                    new { code = "MMSE", text = "依版本完成認知或照護需求評估（工具依院內設定）" }
                }
            }
        };

        foreach (var kv in byCode)
        {
            var p = await context.DiseasePrograms.FirstOrDefaultAsync(x => x.Code == kv.Key);
            if (p == null) continue;

            if (string.IsNullOrWhiteSpace(p.Metadata))
            {
                p.Metadata = JsonSerializer.Serialize(kv.Value, JsonOpts);
                continue;
            }

            // 舊版僅有 intakeCriteria：整包改為臨床＋專案結構
            if (!p.Metadata.Contains("\"clinicalCriteria\"", StringComparison.Ordinal) &&
                p.Metadata.Contains("\"intakeCriteria\"", StringComparison.Ordinal))
                p.Metadata = JsonSerializer.Serialize(kv.Value, JsonOpts);
        }

        await context.SaveChangesAsync();
    }

    /// <summary>以病歷號為鍵冪等新增；四疾病計畫皆有多筆不同狀態之測試資料。</summary>
    private static async Task SeedDemoCasesAsync(CrmDbContext context)
    {
        var programIds = await context.DiseasePrograms.AsNoTracking().ToDictionaryAsync(x => x.Code, x => x.Id);
        if (programIds.Count == 0) return;

        var now = DateTime.UtcNow;

        async Task<CrmCase?> AddCaseIfMissingAsync(
            string chartNumber,
            string programCode,
            string enrollmentNumber,
            CaseStatus status,
            string patientName,
            string? phone1,
            DateTime? enrolledAt,
            DateTime? closedAt,
            string? closedReasonCode,
            string? rejectReasonsJson,
            bool followUp,
            string snapshotNote)
        {
            if (await context.Cases.AnyAsync(c => c.ChartNumber == chartNumber))
                return null;

            var c = new CrmCase
            {
                DiseaseProgramId = programIds[programCode],
                EnrollmentNumber = enrollmentNumber.Length > 32 ? enrollmentNumber[..32] : enrollmentNumber,
                Status = status,
                EnrolledAt = enrolledAt,
                ClosedAt = closedAt,
                ClosedReasonCode = closedReasonCode,
                RejectReasonsJson = rejectReasonsJson,
                PatientName = patientName,
                ChartNumber = chartNumber,
                Phone1 = phone1,
                CaseManagerName = status == CaseStatus.Enrolled || status == CaseStatus.Closed ? "個管師示範" : null,
                FollowUpFlag = followUp,
                FollowUpDate = followUp ? now.AddDays(7) : null,
                FollowUpNote = followUp ? "種子：追蹤備註" : null,
                CreatedAt = now,
                PatientSnapshotJson = JsonSerializer.Serialize(new { note = snapshotNote, program = programCode }, JsonOpts)
            };
            context.Cases.Add(c);
            await context.SaveChangesAsync();
            return c;
        }

        // —— 疼痛照護 ——
        var pain1 = await AddCaseIfMissingAsync(
            "DEMO0001", "PAIN_CARE", $"{now:yyyyMMdd}001",
            CaseStatus.Enrolled, "陳疼痛", "02-2001-0001",
            now.AddDays(-14), null, null, null,
            true, "疼痛照護｜主要示範個案（訪視＋門診）");
        if (pain1 != null)
        {
            context.VisitRecords.Add(new VisitRecord
            {
                CrmCaseId = pain1.Id,
                VisitDate = now.AddDays(-5).Date,
                VisitMode = VisitMode.Phone,
                Phase = VisitPhase.PostDischarge30d,
                ScheduleNextFollowUp = true,
                NextFollowUpAt = now.AddDays(10),
                IntervieweesJson = JsonSerializer.Serialize(new[] { "病人" }),
                AssessmentPayloadJson = JsonSerializer.Serialize(new { chiefComplaint = "追蹤用藥與疼痛指數" }, JsonOpts),
                CreatedAt = now
            });
            context.EncounterReferences.Add(new EncounterReference
            {
                CrmCaseId = pain1.Id,
                Source = "門診",
                VisitedAt = now.AddDays(-12),
                Department = "疼痛門診",
                PhysicianName = "王醫師",
                DiagnosisText = "慢性疼痛追蹤",
                IcdCode = "G89.29"
            });
            await context.SaveChangesAsync();
        }

        var pain2 = await AddCaseIfMissingAsync(
            "SEED-PAIN-02", "PAIN_CARE", "S-PAIN-02",
            CaseStatus.Enrolled, "林痠痛", "02-2002-0002",
            now.AddDays(-30), null, null, null,
            true, "疼痛照護｜第二筆已收案");
        if (pain2 != null)
        {
            context.VisitRecords.Add(new VisitRecord
            {
                CrmCaseId = pain2.Id,
                VisitDate = now.AddDays(-8).Date,
                VisitMode = VisitMode.InPerson,
                Phase = VisitPhase.PostDischarge90d,
                ScheduleNextFollowUp = false,
                IntervieweesJson = JsonSerializer.Serialize(new[] { "病人", "家屬" }),
                AssessmentPayloadJson = JsonSerializer.Serialize(new { chiefComplaint = "術後疼痛控制回診" }, JsonOpts),
                CreatedAt = now
            });
            await context.SaveChangesAsync();
        }

        await AddCaseIfMissingAsync(
            "SEED-PAIN-03", "PAIN_CARE", "S-PAIN-03",
            CaseStatus.PendingIntake, "黃待痛", "02-2003-0003",
            null, null, null, null,
            false, "疼痛照護｜待收案");

        await AddCaseIfMissingAsync(
            "SEED-PAIN-04", "PAIN_CARE", "S-PAIN-04",
            CaseStatus.Closed, "張結痛", "02-2004-0004",
            now.AddDays(-90), now.AddDays(-5), "GOALS_MET", null,
            false, "疼痛照護｜已結案");

        await AddCaseIfMissingAsync(
            "SEED-PAIN-05", "PAIN_CARE", "S-PAIN-05",
            CaseStatus.Rejected, "吳拒痛", "02-2005-0005",
            null, null, null,
            JsonSerializer.Serialize(new[] { new { code = "REFUSE", label = "病人拒絕收案" } }, JsonOpts),
            false, "疼痛照護｜不收案");

        // —— 關節置換 ——
        var joint1 = await AddCaseIfMissingAsync(
            "SEED-JOINT-01", "JOINT_REPLACEMENT", "S-JNT-01",
            CaseStatus.Enrolled, "劉換膝", "04-3001-0001",
            now.AddDays(-21), null, null, null,
            true, "關節置換｜TKA 術後追蹤");
        if (joint1 != null)
        {
            context.EncounterReferences.Add(new EncounterReference
            {
                CrmCaseId = joint1.Id,
                Source = "住院",
                VisitedAt = now.AddDays(-25),
                Department = "骨科",
                DischargeAt = now.AddDays(-20),
                PhysicianName = "趙醫師",
                DiagnosisText = "膝關節置換術後",
                IcdCode = "Z96.651"
            });
            context.VisitRecords.Add(new VisitRecord
            {
                CrmCaseId = joint1.Id,
                VisitDate = now.AddDays(-10).Date,
                VisitMode = VisitMode.Phone,
                Phase = VisitPhase.PostDischarge30d,
                ScheduleNextFollowUp = true,
                NextFollowUpAt = now.AddDays(20),
                IntervieweesJson = JsonSerializer.Serialize(new[] { "病人" }),
                AssessmentPayloadJson = JsonSerializer.Serialize(new { chiefComplaint = "復健進度、傷口照護" }, JsonOpts),
                CreatedAt = now
            });
            await context.SaveChangesAsync();
        }

        await AddCaseIfMissingAsync(
            "SEED-JOINT-02", "JOINT_REPLACEMENT", "S-JNT-02",
            CaseStatus.PendingIntake, "鄭待膝", "04-3002-0002",
            null, null, null, null,
            false, "關節置換｜待收案");

        await AddCaseIfMissingAsync(
            "SEED-JOINT-03", "JOINT_REPLACEMENT", "S-JNT-03",
            CaseStatus.Closed, "許結髖", "04-3003-0003",
            now.AddDays(-120), now.AddDays(-14), "TRANSFER", null,
            false, "關節置換｜轉介結案");

        await AddCaseIfMissingAsync(
            "SEED-JOINT-04", "JOINT_REPLACEMENT", "S-JNT-04",
            CaseStatus.Rejected, "蔡拒髖", "04-3004-0004",
            null, null, null,
            JsonSerializer.Serialize(new[] { new { code = "NOT_CRITERIA", label = "不符合收案條件" } }, JsonOpts),
            false, "關節置換｜不收案");

        // —— 創傷性腦損傷 ——
        var tbi1 = await AddCaseIfMissingAsync(
            "SEED-TBI-01", "TBI", "S-TBI-01",
            CaseStatus.Enrolled, "周腦傷", "05-4001-0001",
            now.AddDays(-45), null, null, null,
            true, "TBI｜急性後追蹤");
        if (tbi1 != null)
        {
            context.EncounterReferences.Add(new EncounterReference
            {
                CrmCaseId = tbi1.Id,
                Source = "急診",
                VisitedAt = now.AddDays(-50),
                Department = "神經外科",
                PhysicianName = "錢醫師",
                DiagnosisText = "創傷性腦損傷",
                IcdCode = "S06.9"
            });
            context.VisitRecords.Add(new VisitRecord
            {
                CrmCaseId = tbi1.Id,
                VisitDate = now.AddDays(-14).Date,
                VisitMode = VisitMode.InPerson,
                Phase = VisitPhase.Other,
                ScheduleNextFollowUp = true,
                NextFollowUpAt = now.AddDays(30),
                IntervieweesJson = JsonSerializer.Serialize(new[] { "主要照顧者" }),
                PrimaryCaregiver = "配偶",
                AssessmentPayloadJson = JsonSerializer.Serialize(new { chiefComplaint = "認知與日常功能評估" }, JsonOpts),
                CreatedAt = now
            });
            await context.SaveChangesAsync();
        }

        await AddCaseIfMissingAsync(
            "SEED-TBI-02", "TBI", "S-TBI-02",
            CaseStatus.PendingIntake, "沈待腦", "05-4002-0002",
            null, null, null, null,
            false, "TBI｜待收案");

        await AddCaseIfMissingAsync(
            "SEED-TBI-03", "TBI", "S-TBI-03",
            CaseStatus.Closed, "韓結腦", "05-4003-0003",
            now.AddDays(-200), now.AddDays(-30), "GOALS_MET", null,
            false, "TBI｜照護目標達成結案");

        // —— 失智症 ——
        await AddCaseIfMissingAsync(
            "DEMO-PENDING", "DEMENTIA", $"{now:yyyyMMdd}P01",
            CaseStatus.PendingIntake, "待收案示範", "03-5001-0001",
            null, null, null, null,
            false, "失智症｜待收案（變更狀態練習）");

        var dem1 = await AddCaseIfMissingAsync(
            "SEED-DEM-01", "DEMENTIA", "S-DEM-01",
            CaseStatus.Enrolled, "楊失智", "03-5002-0002",
            now.AddDays(-60), null, null, null,
            true, "失智症｜社區個管");
        if (dem1 != null)
        {
            context.VisitRecords.Add(new VisitRecord
            {
                CrmCaseId = dem1.Id,
                VisitDate = now.AddDays(-7).Date,
                VisitMode = VisitMode.Phone,
                Phase = VisitPhase.PostDischarge30d,
                ScheduleNextFollowUp = true,
                NextFollowUpAt = now.AddDays(21),
                IntervieweesJson = JsonSerializer.Serialize(new[] { "主要照顧者", "病人" }),
                PrimaryCaregiver = "女兒",
                AssessmentPayloadJson = JsonSerializer.Serialize(new { chiefComplaint = "用藥遵從、行為問題" }, JsonOpts),
                CreatedAt = now
            });
            context.EncounterReferences.Add(new EncounterReference
            {
                CrmCaseId = dem1.Id,
                Source = "門診",
                VisitedAt = now.AddDays(-15),
                Department = "神經內科",
                PhysicianName = "孫醫師",
                DiagnosisText = "阿茲海默型失智症",
                IcdCode = "G30.9"
            });
            await context.SaveChangesAsync();
        }

        await AddCaseIfMissingAsync(
            "SEED-DEM-02", "DEMENTIA", "S-DEM-02",
            CaseStatus.Closed, "謝結智", "03-5003-0003",
            now.AddDays(-400), now.AddDays(-60), "OTHER", null,
            false, "失智症｜其他原因結案");

        await AddCaseIfMissingAsync(
            "SEED-DEM-03", "DEMENTIA", "S-DEM-03",
            CaseStatus.Rejected, "馬拒智", "03-5004-0004",
            null, null, null,
            JsonSerializer.Serialize(new[] { new { code = "OTHER", label = "家屬暫無照護需求" } }, JsonOpts),
            false, "失智症｜不收案");
    }
}
