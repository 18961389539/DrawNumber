using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DigitalPainting.Api.Models;
using DigitalPainting.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DigitalPainting.Api.Data;

public static class DbSeeder
{
    public static void EnsureStorage(string storageRoot)
    {
        Directory.CreateDirectory(Path.Combine(storageRoot, "packs"));
        Directory.CreateDirectory(Path.Combine(storageRoot, "avatars"));
        Directory.CreateDirectory(Path.Combine(storageRoot, "attachments"));
        Directory.CreateDirectory(Path.Combine(storageRoot, "works"));
        Directory.CreateDirectory(Path.Combine(storageRoot, "templates"));

        ExcelService.EnsureStudentTemplate(Path.Combine(storageRoot, "templates", "student_import_template.xlsx"));
    }

    // 正式环境禁用演示数据时，空库通过显式配置引导首个管理员账号。
    public static async Task EnsureAdminAsync(AppDbContext db, IConfiguration config)
    {
        if (await db.Users.AnyAsync()) return;

        var username = string.IsNullOrWhiteSpace(config["Bootstrap:AdminUsername"])
            ? "admin"
            : config["Bootstrap:AdminUsername"]!.Trim();
        var password = config["Bootstrap:AdminPassword"];

        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
        {
            throw new InvalidOperationException(
                "数据库为空且未配置首个管理员。请设置 Bootstrap:AdminPassword（至少 8 位），" +
                "可选设置 Bootstrap:AdminUsername、Bootstrap:AdminEmail。");
        }

        var dept = await db.Departments.OrderBy(d => d.Id).FirstOrDefaultAsync();
        if (dept == null)
        {
            dept = new SysDepartment { Name = "默认学院", Code = "DEFAULT" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
        }

        db.Users.Add(new SysUser
        {
            Username = username,
            Email = string.IsNullOrWhiteSpace(config["Bootstrap:AdminEmail"])
                ? $"{username}@localhost"
                : config["Bootstrap:AdminEmail"]!.Trim(),
            DisplayName = "系统管理员",
            Role = "admin",
            StudentPermission = "系统管理权限",
            DepartmentId = dept.Id,
            PasswordHash = PasswordHelper.Hash(password),
            Bio = "由启动配置初始化，请登录后立即修改密码"
        });
        await db.SaveChangesAsync();
    }

    public static async Task SeedAsync(AppDbContext db, string storageRoot)
    {
        EnsureStorage(storageRoot);

        if (await db.Users.AnyAsync()) return;

        // 1. Departments
        var depts = new[]
        {
            new SysDepartment { Name = "数字媒体学院", Code = "DM01" },
            new SysDepartment { Name = "游戏美术教研室", Code = "GA02" },
            new SysDepartment { Name = "影视动画实训班", Code = "FA03" }
        };
        db.Departments.AddRange(depts);
        await db.SaveChangesAsync();

        // 2. Users (admin, 2 teachers, 6 students)
        var users = new List<SysUser>
        {
            new() { Username = "admin", Email = "admin@school.edu.cn", DisplayName = "系统超级管理员", Role = "admin", StudentPermission = "系统管理权限", DepartmentId = depts[0].Id, IsOnline = true, LastLoginAt = DateTime.UtcNow, PasswordHash = PasswordHelper.Hash("Admin123!"), Bio = "负责教务管理、数据统计与平台运维保障" },
            new() { Username = "teacher1", Email = "zhang.art@school.edu.cn", DisplayName = "张明远老师", Role = "teacher", StudentPermission = "授课教师权限", DepartmentId = depts[1].Id, IsOnline = true, LastLoginAt = DateTime.UtcNow.AddMinutes(-12), PasswordHash = PasswordHelper.Hash("Teacher123!"), Bio = "主讲数字绘画基础、角色设计、场景绘画与游戏美术反馈" },
            new() { Username = "teacher2", Email = "li.aigc@school.edu.cn", DisplayName = "李思琪老师", Role = "teacher", StudentPermission = "授课教师权限", DepartmentId = depts[2].Id, IsOnline = true, LastLoginAt = DateTime.UtcNow.AddMinutes(-25), PasswordHash = PasswordHelper.Hash("Teacher123!"), Bio = "主讲 AIGC、StableDiffusion、ZBrush 3D 雕刻与 PBR 次世代角色" },
            new() { Username = "student1", Email = "chen.haoran@school.edu.cn", DisplayName = "陈浩然", Role = "student", StudentPermission = "高级实训权限", DepartmentId = depts[0].Id, IsOnline = true, LastLoginAt = DateTime.UtcNow.AddMinutes(-5), PasswordHash = PasswordHelper.Hash("Student123!"), Bio = "数字媒体艺术 24 级本科生，主攻角色设计与 PBR 次世代建模" },
            new() { Username = "student2", Email = "lin.yuxin@school.edu.cn", DisplayName = "林语欣", Role = "student", StudentPermission = "标准实训权限", DepartmentId = depts[1].Id, IsOnline = true, LastLoginAt = DateTime.UtcNow.AddMinutes(-18), PasswordHash = PasswordHelper.Hash("Student123!"), Bio = "游戏美术方向学员，擅长概念场景与光影氛围绘制" },
            new() { Username = "student3", Email = "wang.zixuan@school.edu.cn", DisplayName = "王子轩", Role = "student", StudentPermission = "标准实训权限", DepartmentId = depts[2].Id, IsOnline = false, LastLoginAt = DateTime.UtcNow.AddHours(-3), PasswordHash = PasswordHelper.Hash("Student123!"), Bio = "影视动画方向学员，专注于 AI 辅助分镜与角色雕刻" },
            new() { Username = "student4", Email = "zhao.ruoxi@school.edu.cn", DisplayName = "赵若曦", Role = "student", StudentPermission = "标准实训权限", DepartmentId = depts[0].Id, IsOnline = true, LastLoginAt = DateTime.UtcNow.AddMinutes(-42), PasswordHash = PasswordHelper.Hash("Student123!"), Bio = "数字绘画与 StableDiffusion 工作流方向" },
            new() { Username = "student5", Email = "zhou.yifan@school.edu.cn", DisplayName = "周逸凡", Role = "student", StudentPermission = "标准实训权限", DepartmentId = depts[1].Id, IsOnline = false, LastLoginAt = DateTime.UtcNow.AddDays(-1), PasswordHash = PasswordHelper.Hash("Student123!"), Bio = "ZBrush 高模雕刻与角色三视图练习" },
            new() { Username = "student6", Email = "wu.jiayi@school.edu.cn", DisplayName = "吴佳怡", Role = "student", StudentPermission = "旁听权限", DepartmentId = depts[2].Id, IsOnline = false, LastLoginAt = DateTime.UtcNow.AddDays(-2), PasswordHash = PasswordHelper.Hash("Student123!"), Bio = "跨专业选修 AIGC 与数字绘画基础" }
        };
        db.Users.AddRange(users);
        await db.SaveChangesAsync();

        var admin = users[0];
        var t1 = users[1];
        var t2 = users[2];
        var students = users.Skip(3).ToList();

        // 3. 9 Required Core Courses + 1 Unpublished Draft Course (for [发布课程] demo)
        var courseSpecs = new[]
        {
            new { Code = "C-01", Title = "AIGC基础课程", Category = "AIGC 创意基础", Type = "录播实训课", Plan = "2026秋季数媒实训计划A", Hours = 1.5, Teacher = t2.Id, Pub = true, Ext = ".json", Soft = "AIGC 提示词与通用工作流", Desc = "系统讲解生成式人工智能核心原理、提示词工程语法、图像/视频版权规范及商业应用工作流（≥1.5小时，含4套实训工程）。" },
            new { Code = "C-02", Title = "StableDiffusion综合应用课程", Category = "AI 绘画工作流", Type = "培训项目", Plan = "2026秋季AIGC专项培训", Hours = 12.0, Teacher = t2.Id, Pub = true, Ext = ".json", Soft = "SD WebUI / ComfyUI 1.x", Desc = "全面掌握 Checkpoint/LoRA 训练、ControlNet 线稿控图、局部重绘与 ComfyUI 节点编排全流程（≥12小时，含4套工程）。" },
            new { Code = "C-03", Title = "AI生成图像课程", Category = "AI 视觉生成", Type = "录播实训课", Plan = "2026秋季数媒实训计划A", Hours = 2.5, Teacher = t2.Id, Pub = true, Ext = ".psd", Soft = "Photoshop + AI Plugin", Desc = "聚焦商业海报、概念原画与插画的 AI 生图技法与后期精修融合（≥2.5小时，含4套工程）。" },
            new { Code = "C-04", Title = "AI生成视频课程", Category = "AI 影视动画", Type = "录播实训课", Plan = "2026影视动画实训计划", Hours = 3.0, Teacher = t2.Id, Pub = true, Ext = ".mp4proj.json", Soft = "AI Video & Premiere", Desc = "涵盖图生视频、镜头运动控制、角色一致性保持与 AI 动态短片剪辑合成（≥3小时，含4套工程）。" },
            new { Code = "C-05", Title = "数字绘画软件基础课程", Category = "数字绘画基础", Type = "线下课程", Plan = "2026数绘基础开班计划", Hours = 3.0, Teacher = t1.Id, Pub = true, Ext = ".psd", Soft = "Photoshop / Clip Studio Paint", Desc = "结合 XP-Pen Deco Pro MW Gen2 数位板8192级压感与±60°侧锋倾斜特性，掌握图层、笔刷、混色与线稿实操（≥3小时，含4套工程）。" },
            new { Code = "C-06", Title = "Zbrush3D数字雕刻课程", Category = "三维数字雕刻", Type = "录播实训课", Plan = "2026游戏美术进阶计划", Hours = 6.0, Teacher = t2.Id, Pub = true, Ext = ".ztl", Soft = "ZBrush 2025", Desc = "掌握 ZBrush 笔刷系统、Dynamesh 塑形、解剖比例雕刻与高模细节刻画（≥6小时，含4套工程）。" },
            new { Code = "C-07", Title = "角色设计基础课程", Category = "游戏角色美术", Type = "录播实训课", Plan = "2026游戏美术进阶计划", Hours = 2.0, Teacher = t1.Id, Pub = true, Ext = ".psd", Soft = "Photoshop CC", Desc = "讲解角色剪影构成、色彩搭配、服饰道具设定及三视图规范绘制（≥2小时，含4套工程）。" },
            new { Code = "C-08", Title = "场景绘画课程", Category = "游戏场景美术", Type = "录播实训课", Plan = "2026游戏美术进阶计划", Hours = 5.0, Teacher = t1.Id, Pub = true, Ext = ".psd", Soft = "Photoshop CC", Desc = "深入剖析一点/两点/三点透视、大气透视光影氛围、自然与建筑概念场景绘制（≥5小时，含4套工程）。" },
            new { Code = "C-09", Title = "PBR次世代角色课程", Category = "次世代游戏制作", Type = "培训项目", Plan = "2026次世代角色专项班", Hours = 5.0, Teacher = t1.Id, Pub = true, Ext = ".spp", Soft = "Maya + Substance 3D Painter", Desc = "完整覆盖中低模拓扑、UV拆分、法线AO烘焙及 PBR 金属度/粗糙度材质绘制（≥5小时，专项包含不少于2课时、每课时≥30分钟实操演示，含4套工程）。" },
            new { Code = "C-10", Title = "数字绘本与分镜拓展（未发布草稿）", Category = "数字绘画拓展", Type = "录播实训课", Plan = "2027春季预研教学计划", Hours = 2.0, Teacher = t1.Id, Pub = false, Ext = ".psd", Soft = "Photoshop CC", Desc = "待发布课程草稿，用于教师端[预览课程]与[发布课程]功能闭环演示。" }
        };

        var courses = new List<EduCourse>();
        foreach (var cs in courseSpecs)
        {
            var course = new EduCourse
            {
                Code = cs.Code,
                Title = cs.Title,
                Category = cs.Category,
                CourseType = cs.Type,
                TeachingPlanName = cs.Plan,
                Description = cs.Desc,
                RequiredHours = cs.Hours,
                IsPublished = cs.Pub,
                TeacherId = cs.Teacher,
                CoverUrl = $"/api/portal/course-cover/{cs.Code}",
                OpenStartAt = DateTime.UtcNow.AddDays(-30),
                OpenEndAt = DateTime.UtcNow.AddDays(180)
            };
            courses.Add(course);
        }
        db.Courses.AddRange(courses);
        await db.SaveChangesAsync();

        // Course Plans + Chapters/Tasks + 36 Project Packs
        var allTasks = new List<EduChapterTask>();
        var allResources = new List<EduResourceFile>();
        var packSeq = 1;

        for (int i = 0; i < courses.Count; i++)
        {
            var c = courses[i];
            var spec = courseSpecs[i];
            db.CoursePlans.Add(new EduCoursePlan
            {
                CourseId = c.Id,
                PlanName = c.TeachingPlanName,
                QrTargetPath = $"/mobile/course/{c.Id}",
                TrainingProjectCount = spec.Type == "培训项目" ? 2 : 0,
                OfflineClassCount = spec.Type == "线下课程" ? 2 : 0
            });

            if (c.Code == "C-09")
            {
                // PBR 次世代角色课程: 严格满足 ≥5小时 + 演示不少于2课时(每课时≥30分钟)
                var pbrTasks = new[]
                {
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 1, ChapterTitle = "第一章 次世代角色拓扑与UV拆解", SectionTitle = "第一节 角色低模拓扑规范（演示课时1）", TaskTitle = "【重点演示课时1】次世代角色头部与盔甲低模拓扑实操（35分钟）", TaskType = "video", DurationSeconds = 2100, Resolution = "1080P", IsDemoLesson = true, SortOrder = 1, ArticleContent = "演示重点：脸部循环布线、关节形变预留与高效 UV 岛排布规范。" },
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 1, ChapterTitle = "第一章 次世代角色拓扑与UV拆解", SectionTitle = "第二节 八猴烘焙法线与AO贴图", TaskTitle = "高模烘焙法线、曲率与厚度贴图全流程（90分钟）", TaskType = "video", DurationSeconds = 5400, Resolution = "1080P", IsDemoLesson = false, SortOrder = 2 },
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 2, ChapterTitle = "第二章 PBR材质与Substance Painter实战", SectionTitle = "第一节 皮肤与金属战甲PBR绘制（演示课时2）", TaskTitle = "【重点演示课时2】PBR 战损金属与次表面皮肤质感实操（36分钟）", TaskType = "video", DurationSeconds = 2160, Resolution = "1080P", IsDemoLesson = true, SortOrder = 3, ArticleContent = "演示重点：Albedo/Roughness/Metallic 三通道校准与八猴实时渲染出图。" },
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 2, ChapterTitle = "第二章 PBR材质与Substance Painter实战", SectionTitle = "第二节 次世代角色灯光渲染与直播答疑", TaskTitle = "次世代角色作品灯光渲染与在线直播点评", TaskType = "live", DurationSeconds = 5400, Resolution = "1080P", LiveStatus = "直播中", SortOrder = 4 },
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 2, ChapterTitle = "第二章 PBR材质与Substance Painter实战", SectionTitle = "第三节 PBR次世代角色综合实训作业", TaskTitle = "提交个人 PBR 次世代角色贴图渲染作品与源文件", TaskType = "homework", DurationSeconds = 3600, Resolution = "1080P", SortOrder = 5 }
                };
                allTasks.AddRange(pbrTasks);
            }
            else if (c.Code != "C-10")
            {
                var totalSecs = (int)(spec.Hours * 3600);
                var t1Secs = (int)(totalSecs * 0.45);
                var t2Secs = (int)(totalSecs * 0.55);
                allTasks.AddRange(new[]
                {
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 1, ChapterTitle = $"第一章 {c.Title}核心理论与环境搭建", SectionTitle = "第一节 基础原理与数位板压感校准", TaskTitle = $"{c.Title} - 原理精讲与软件配置（1080P）", TaskType = "video", DurationSeconds = t1Secs, Resolution = "1080P", SortOrder = 1, ArticleContent = $"本节包含《{c.Title}》的图文讲义与 1080P 教学视频重点笔记。" },
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 1, ChapterTitle = $"第一章 {c.Title}核心理论与环境搭建", SectionTitle = "第二节 图文讲义与音频扩展导读", TaskTitle = $"{c.Title} - 扩展音频与图文参考手册", TaskType = "article", DurationSeconds = 900, Resolution = "1080P", SortOrder = 2, ArticleContent = $"【核心要点】1. 结合 XP-Pen Deco Pro MW Gen2 的 8192 级压感进行笔触层次控制；2. 配合课程工程包进行实操练习。" },
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 2, ChapterTitle = $"第二章 {c.Title}综合案例实操", SectionTitle = "第一节 商业案例全流程演练", TaskTitle = $"{c.Title} - 完整案例实战演示（1080P）", TaskType = "video", DurationSeconds = t2Secs, Resolution = "1080P", SortOrder = 3 },
                    new EduChapterTask { CourseId = c.Id, ChapterIndex = 2, ChapterTitle = $"第二章 {c.Title}综合案例实操", SectionTitle = "第二节 阶段实训作业与直播点评", TaskTitle = $"{c.Title} - 阶段作品点评（直播回看/预约）", TaskType = i % 2 == 0 ? "live" : "homework", DurationSeconds = 1800, Resolution = "1080P", LiveStatus = i % 2 == 0 ? "未开始" : "", SortOrder = 4 }
                });
            }
            else
            {
                allTasks.Add(new EduChapterTask { CourseId = c.Id, ChapterIndex = 1, ChapterTitle = "第一章 绘本构图草稿", SectionTitle = "第一节 情绪板与线稿", TaskTitle = "草稿课程任务（未发布）", TaskType = "video", DurationSeconds = 3600, Resolution = "1080P", SortOrder = 1 });
            }

            // 9 core courses * 4 project packs = 36 downloadable project packs!
            if (c.Code != "C-10")
            {
                for (int p = 1; p <= 4; p++)
                {
                    var packCode = $"RES-{c.Code}-{p:02d}";
                    var zipName = $"{packCode}_{c.Title}_实训工程包{p}.zip";
                    var relPath = Path.Combine("packs", zipName);
                    var fullPath = Path.Combine(storageRoot, relPath);
                    var (size, sha) = EnsureProjectPackZip(fullPath, packCode, c.Title, p, spec.Soft, spec.Ext);

                    allResources.Add(new EduResourceFile
                    {
                        CourseId = c.Id,
                        PackCode = packCode,
                        Title = $"【工程包#{packSeq:02d}】{c.Title} - 实训工程文件第 {p} 套",
                        FileCategory = "project_pack",
                        FileName = zipName,
                        FileFormat = spec.Ext,
                        SoftwareVersion = spec.Soft,
                        FileSizeBytes = size,
                        Sha256Hash = sha,
                        StoragePath = relPath,
                        AcceptanceStatus = "模拟资源",
                        UploadedBy = c.TeacherId
                    });
                    packSeq++;
                }

                // Also add 1 courseware PDF/doc per course for resource management richness
                allResources.Add(new EduResourceFile
                {
                    CourseId = c.Id,
                    PackCode = $"DOC-{c.Code}",
                    Title = $"{c.Title} - 项目实训任务书与评分标准",
                    FileCategory = "document",
                    FileName = $"{c.Code}_实训任务书.txt",
                    FileFormat = ".txt",
                    SoftwareVersion = "通用文档",
                    FileSizeBytes = EnsureTextDoc(Path.Combine(storageRoot, "packs", $"{c.Code}_实训任务书.txt"), c.Title, c.Description),
                    Sha256Hash = "doc-verified",
                    StoragePath = Path.Combine("packs", $"{c.Code}_实训任务书.txt"),
                    AcceptanceStatus = "模拟资源",
                    UploadedBy = c.TeacherId
                });
            }
        }
        db.ChapterTasks.AddRange(allTasks);
        db.ResourceFiles.AddRange(allResources);
        await db.SaveChangesAsync();

        // 4. Course Members, Activities, Heartbeats, Notes, Q&A
        var rnd = new Random(20261202);
        var publishedCourses = courses.Where(c => c.IsPublished).ToList();
        foreach (var stu in students)
        {
            for (int ci = 0; ci < publishedCourses.Count; ci++)
            {
                var course = publishedCourses[ci];
                var tasks = allTasks.Where(t => t.CourseId == course.Id).ToList();
                var completedCount = Math.Min(tasks.Count, (stu.Id + ci) % (tasks.Count + 1));
                var completedIds = tasks.Take(completedCount).Select(t => t.Id).ToList();
                var pct = tasks.Count > 0 ? Math.Round(completedCount * 100.0 / tasks.Count, 1) : 0;

                db.CourseMembers.Add(new EduCourseMember
                {
                    CourseId = course.Id,
                    UserId = stu.Id,
                    IsEnrolled = true,
                    IsFavorite = (stu.Id + ci) % 3 == 0,
                    ProgressPercent = pct,
                    CompletedTaskIdsJson = JsonSerializer.Serialize(completedIds),
                    JoinedAt = DateTime.UtcNow.AddDays(-25 + ci),
                    UpdatedAt = DateTime.UtcNow.AddHours(-ci)
                });

                db.StudentActivities.Add(new EduStudentActivity
                {
                    CourseId = course.Id,
                    UserId = stu.Id,
                    ActionType = ci % 2 == 0 ? "start_study" : "join_course",
                    Description = $"{stu.DisplayName} {(ci % 2 == 0 ? "开始学习" : "加入课程")}《{course.Title}》",
                    CreatedAt = DateTime.UtcNow.AddDays(-rnd.Next(1, 20))
                });

                if (tasks.Count > 0)
                {
                    db.StudyHeartbeats.Add(new EduStudyHeartbeat
                    {
                        UserId = stu.Id,
                        CourseId = course.Id,
                        TaskId = tasks[0].Id,
                        DeltaSeconds = 1200 + rnd.Next(300, 3600),
                        LastPositionSeconds = 640,
                        DeviceType = ci % 3 == 0 ? "ipad" : ci % 3 == 1 ? "mobile" : "pc",
                        RecordedAt = DateTime.UtcNow.AddDays(-rnd.Next(0, 14))
                    });
                }

                db.Attendances.Add(new SysAttendance
                {
                    UserId = stu.Id,
                    CourseId = course.Id,
                    AttendDate = DateTime.UtcNow.AddDays(-ci - 1).ToString("yyyy-MM-dd"),
                    Status = (stu.Id + ci) % 7 == 0 ? "late" : "present",
                    DurationMinutes = 45
                });
            }
        }

        // Sample shared notes & Q&A with cloud attachment
        var pbrCourse = courses.First(c => c.Code == "C-09");
        var pbrTask = allTasks.First(t => t.CourseId == pbrCourse.Id);
        var sdCourse = courses.First(c => c.Code == "C-02");
        var sdTask = allTasks.First(t => t.CourseId == sdCourse.Id);

        db.TaskNotes.AddRange(
            new EduTaskNote { CourseId = pbrCourse.Id, TaskId = pbrTask.Id, UserId = students[0].Id, Content = "【学友分享笔记】面部拓扑眼眶与嘴角循环线必须闭环，法线烘焙前需检查低模软硬边与 UV 接缝是否一致。", IsSharedToClassmates = true, CreatedAt = DateTime.UtcNow.AddDays(-2) },
            new EduTaskNote { CourseId = pbrCourse.Id, TaskId = pbrTask.Id, UserId = students[1].Id, Content = "使用 XP-Pen 侧锋 60° 倾斜在 SP 中绘制战甲磨损边缘效果非常自然，建议将快捷拨盘映射为笔刷大小调整。", IsSharedToClassmates = true, CreatedAt = DateTime.UtcNow.AddDays(-1) },
            new EduTaskNote { CourseId = sdCourse.Id, TaskId = sdTask.Id, UserId = students[0].Id, Content = "个人私密笔记：ControlNet Lineart 权重控制在 0.75-0.85 时保留线稿结构最稳。", IsSharedToClassmates = false, CreatedAt = DateTime.UtcNow.AddHours(-10) }
        );

        db.TaskQuestions.AddRange(
            new EduTaskQuestion
            {
                CourseId = pbrCourse.Id,
                TaskId = pbrTask.Id,
                UserId = students[0].Id,
                Title = "八猴烘焙法线时盔甲边缘出现黑边怎么处理？",
                Content = "我在导出 FBX 后用 Marmoset 烘焙法线贴图，肩甲转折处有轻微黑边，已上传 UV 截图云附件请老师帮忙看看。",
                CloudAttachmentName = "shoulder_uv_check.txt",
                CloudAttachmentUrl = "/api/learning/attachment-demo/shoulder_uv_check.txt",
                ReplyContent = "这是典型硬边未断开 UV 导致的：将 90° 硬边位置对应的 UV 切开并留出 4-8px Padding 间距即可消除。",
                RepliedBy = t1.Id,
                RepliedAt = DateTime.UtcNow.AddHours(-6),
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            },
            new EduTaskQuestion
            {
                CourseId = sdCourse.Id,
                TaskId = sdTask.Id,
                UserId = students[3].Id,
                Title = "ComfyUI 中如何串联双 ControlNet 控制角色姿势与景深？",
                Content = "请教老师 OpenPose 和 Depth 节点的权重分配建议。",
                CreatedAt = DateTime.UtcNow.AddHours(-4)
            }
        );

        // 5. Groups & Topics (joined, authored, replied, favorited)
        var grp1 = new EduGroup { Name = "PBR次世代角色与ZBrush研习社", Description = "交流高模雕刻、拓扑烘焙与Substance材质技巧", CourseId = pbrCourse.Id, CreatedBy = t1.Id };
        var grp2 = new EduGroup { Name = "AIGC与StableDiffusion工作流小组", Description = "分享提示词配方、ControlNet控图与AI辅助概念设计", CourseId = sdCourse.Id, CreatedBy = t2.Id };
        db.Groups.AddRange(grp1, grp2);
        await db.SaveChangesAsync();

        foreach (var stu in students)
        {
            db.GroupMembers.Add(new EduGroupMember { GroupId = grp1.Id, UserId = stu.Id });
            if (stu.Id % 2 == 0) db.GroupMembers.Add(new EduGroupMember { GroupId = grp2.Id, UserId = stu.Id });
        }

        var topic1 = new EduGroupTopic { GroupId = grp1.Id, CourseId = pbrCourse.Id, AuthorId = students[0].Id, Title = "分享一套次世代金属粗糙度微表面质感参考表", Content = "整理了铁、铜、烤漆、旧化皮革的 Roughness 参考区间，欢迎大家补充讨论。", TopicType = "话题", CreatedAt = DateTime.UtcNow.AddDays(-3) };
        var topic2 = new EduGroupTopic { GroupId = grp2.Id, CourseId = sdCourse.Id, AuthorId = students[1].Id, Title = "SD+PS 结合手绘线稿出概念场景图实践总结", Content = "先用 XP-Pen 数位板画透视灰阶草图，再用 Depth+Lineart 生成气氛底稿，最后回 PS 细化。", TopicType = "话题", CreatedAt = DateTime.UtcNow.AddDays(-2) };
        var topic3 = new EduGroupTopic { GroupId = grp1.Id, CourseId = courses[6].Id, AuthorId = t1.Id, Title = "本周角色设计三视图比例自查清单", Content = "请大家提交本周角色设定前先核对头身比、装备结构合理性与配色主次。", TopicType = "问题", CreatedAt = DateTime.UtcNow.AddDays(-1) };
        db.GroupTopics.AddRange(topic1, topic2, topic3);
        await db.SaveChangesAsync();

        db.GroupTopicReplies.AddRange(
            new EduGroupTopicReply { TopicId = topic1.Id, AuthorId = students[1].Id, Content = "很实用！加上皮肤次表面散射参数就更完整了。" },
            new EduGroupTopicReply { TopicId = topic2.Id, AuthorId = students[0].Id, Content = "灰阶构图起稿确实比纯抽卡稳定太多。" },
            new EduGroupTopicReply { TopicId = topic3.Id, AuthorId = students[0].Id, Content = "收到老师，已按七头身标准重新修正剪影。" }
        );
        db.GroupTopicFavorites.AddRange(
            new EduGroupTopicFavorite { TopicId = topic1.Id, UserId = students[0].Id },
            new EduGroupTopicFavorite { TopicId = topic2.Id, UserId = students[0].Id }
        );

        // 6. Question Bank & 3-State Exams
        var questions = new List<EduQuestion>
        {
            new() { CourseId = pbrCourse.Id, ChapterTaskId = pbrTask.Id, QuestionType = "single", Stem = "PBR 金属度工作流中，纯非金属材质的 Metallic 值通常应设为多少？", OptionsJson = "[\"A. 0.0\",\"B. 0.5\",\"C. 0.85\",\"D. 1.0\"]", CorrectAnswer = "A", Analysis = "非金属绝缘体金属度为 0.0。", Difficulty = "基础", CreatedBy = t1.Id },
            new() { CourseId = pbrCourse.Id, ChapterTaskId = pbrTask.Id, QuestionType = "multiple", Stem = "次世代角色贴图烘焙常用的基础辅助贴图包括哪些？", OptionsJson = "[\"A. Normal 法线贴图\",\"B. AO 环境光遮蔽\",\"C. Curvature 曲率贴图\",\"D. MP3 音频流\"]", CorrectAnswer = "A,B,C", Analysis = "Normal、AO、Curvature 均为 SP 智能材质的核心输入贴图。", Difficulty = "中等", CreatedBy = t1.Id },
            new() { CourseId = courses[4].Id, QuestionType = "judge", Stem = "XP-Pen Deco Pro MW Gen2 支持 8,192 级压感输出及 ±60° 侧锋倾斜感应。", OptionsJson = "[\"对\",\"错\"]", CorrectAnswer = "对", Analysis = "符合设备硬件参数要求。", Difficulty = "基础", CreatedBy = t1.Id },
            new() { CourseId = sdCourse.Id, ChapterTaskId = sdTask.Id, QuestionType = "fill", Stem = "在 StableDiffusion 生态中，用于控制人物骨骼姿态、线稿或深度的主流插件体系名称是 ________。", OptionsJson = "[]", CorrectAnswer = "ControlNet", Analysis = "ControlNet 提供姿态、线稿、深度等多条件精准控制。", Difficulty = "基础", CreatedBy = t2.Id },
            new() { CourseId = pbrCourse.Id, ChapterTaskId = pbrTask.Id, QuestionType = "essay", Stem = "简述如何将 ZBrush 雕刻高模与低模拓扑结合，完成一套完整的 PBR 次世代角色资产交付。", OptionsJson = "[]", CorrectAnswer = "高模雕刻->低模拓扑与UV展开->Marmoset/SP烘焙法线AO->SP分层绘制PBR材质->引擎/八猴实时渲染验证", Analysis = "考察全流程管线理解。", Difficulty = "综合", CreatedBy = t1.Id }
        };
        db.Questions.AddRange(questions);
        await db.SaveChangesAsync();

        var exam1 = new EduExam { CourseId = pbrCourse.Id, Title = "PBR次世代角色管线专项理论考核", ExamCategory = "专项考试", DurationMinutes = 45, TotalScore = 100, QuestionIdsJson = JsonSerializer.Serialize(new[] { questions[0].Id, questions[1].Id, questions[4].Id }), CreatedBy = t1.Id };
        var exam2 = new EduExam { CourseId = courses[4].Id, Title = "数字绘画基础与数位板实操线下开班线上考试", ExamCategory = "线下课程开班线上考试", DurationMinutes = 30, TotalScore = 100, QuestionIdsJson = JsonSerializer.Serialize(new[] { questions[2].Id, questions[0].Id }), CreatedBy = t1.Id };
        var exam3 = new EduExam { CourseId = sdCourse.Id, Title = "StableDiffusion 培训项目综合测试", ExamCategory = "培训项目考试", DurationMinutes = 40, TotalScore = 100, QuestionIdsJson = JsonSerializer.Serialize(new[] { questions[3].Id, questions[1].Id }), CreatedBy = t2.Id };
        db.Exams.AddRange(exam1, exam2, exam3);
        await db.SaveChangesAsync();

        // Ensure student1 has all 3 states: graded, ungraded, unsubmitted!
        db.ExamRecords.AddRange(
            new EduExamRecord
            {
                ExamId = exam2.Id,
                UserId = students[0].Id,
                Status = "graded",
                AnswersJson = JsonSerializer.Serialize(new Dictionary<string, string> { [questions[2].Id.ToString()] = "对", [questions[0].Id.ToString()] = "A" }),
                ObjectiveScore = 100,
                SubjectiveScore = 0,
                TotalScore = 94,
                TeacherComment = "基础概念扎实，数位板压感与 PBR 金属度理解准确。",
                SubmittedAt = DateTime.UtcNow.AddDays(-4),
                GradedAt = DateTime.UtcNow.AddDays(-3),
                GradedBy = t1.Id
            },
            new EduExamRecord
            {
                ExamId = exam1.Id,
                UserId = students[0].Id,
                Status = "ungraded",
                AnswersJson = JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    [questions[0].Id.ToString()] = "A",
                    [questions[1].Id.ToString()] = "A,B,C",
                    [questions[4].Id.ToString()] = "先在 ZBrush 完成高模细节，再进行低模拓扑与合理 UV 分组，接着烘焙 Normal/AO/Curvature，最后进入 Substance Painter 完成金属与皮肤 PBR 材质。"
                }),
                ObjectiveScore = 60,
                SubjectiveScore = 0,
                TotalScore = 60,
                SubmittedAt = DateTime.UtcNow.AddHours(-5)
            },
            new EduExamRecord
            {
                ExamId = exam3.Id,
                UserId = students[0].Id,
                Status = "unsubmitted",
                AnswersJson = "{}"
            },
            // Extra records for other students so teacher [试卷批阅] has rich list
            new EduExamRecord { ExamId = exam1.Id, UserId = students[1].Id, Status = "ungraded", AnswersJson = JsonSerializer.Serialize(new Dictionary<string, string> { [questions[0].Id.ToString()] = "A", [questions[1].Id.ToString()] = "A,B", [questions[4].Id.ToString()] = "通过八猴烘焙贴图后进 SP 上色。" }), ObjectiveScore = 40, TotalScore = 40, SubmittedAt = DateTime.UtcNow.AddHours(-8) },
            new EduExamRecord { ExamId = exam2.Id, UserId = students[1].Id, Status = "graded", AnswersJson = "{}", ObjectiveScore = 88, TotalScore = 88, TeacherComment = "完成良好。", SubmittedAt = DateTime.UtcNow.AddDays(-5), GradedAt = DateTime.UtcNow.AddDays(-4), GradedBy = t1.Id }
        );

        // 7. Homeworks, Game Art / Film Animation Works & Feedback Appointments
        var sampleArtDataUrl = CreateSampleArtworkSvgDataUri("赛博机甲女战士概念设定（初稿）", "#1e293b", "#38bdf8", "#f472b6");
        var sampleSceneDataUrl = CreateSampleArtworkSvgDataUri("古风悬空古城气氛场景（透视稿）", "#0f172a", "#f59e0b", "#34d399");

        var hw1 = new EduHomework
        {
            CourseId = pbrCourse.Id,
            TaskId = pbrTask.Id,
            UserId = students[0].Id,
            SubmissionType = "game_art",
            Title = "游戏美术作品：赛博机甲角色概念与三视图",
            Description = "使用 XP-Pen 数位板绘制剪影与盔甲结构线稿，已附上分层说明。",
            FileName = "cyber_mecha_v1.png",
            FileUrl = sampleArtDataUrl,
            PreviewImageUrl = sampleArtDataUrl,
            Score = 91,
            TeacherFeedback = "剪影辨识度很强，肩甲机械转折结构合理，建议加强面部高光与冷暖反光对比。",
            Status = "graded",
            Version = 1,
            SubmittedAt = DateTime.UtcNow.AddDays(-3),
            GradedAt = DateTime.UtcNow.AddDays(-2),
            GradedBy = t1.Id
        };
        var hw2 = new EduHomework
        {
            CourseId = courses[7].Id,
            TaskId = allTasks.First(t => t.CourseId == courses[7].Id).Id,
            UserId = students[1].Id,
            SubmissionType = "film_animation",
            Title = "影视动画气氛图：悬空古城黄昏透视场景",
            Description = "两点透视构建建筑群，重点尝试暖色夕阳与冷色暗部空气透视。",
            FileName = "floating_city_concept.png",
            FileUrl = sampleSceneDataUrl,
            PreviewImageUrl = sampleSceneDataUrl,
            Status = "pending",
            Version = 1,
            SubmittedAt = DateTime.UtcNow.AddHours(-7)
        };
        var hw3 = new EduHomework
        {
            CourseId = courses[4].Id,
            TaskId = allTasks.First(t => t.CourseId == courses[4].Id).Id,
            UserId = students[0].Id,
            SubmissionType = "homework",
            Title = "数位板压感与线条排线基础练习作业",
            Description = "完成 8192 级压感轻重过渡与 ±60° 侧锋排线练习。",
            FileName = "line_weight_practice.png",
            FileUrl = sampleArtDataUrl,
            PreviewImageUrl = sampleArtDataUrl,
            Score = 95,
            TeacherFeedback = "线条流畅度与起落笔轻重控制优异。",
            Status = "graded",
            Version = 1,
            SubmittedAt = DateTime.UtcNow.AddDays(-6),
            GradedAt = DateTime.UtcNow.AddDays(-5),
            GradedBy = t1.Id
        };
        db.Homeworks.AddRange(hw1, hw2, hw3);
        await db.SaveChangesAsync();

        db.FeedbackAppointments.AddRange(
            new EduFeedbackAppointment
            {
                HomeworkId = hw1.Id,
                CourseId = pbrCourse.Id,
                StudentId = students[0].Id,
                TeacherId = t1.Id,
                PreferredTime = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd") + " 14:30-15:00",
                TopicNote = "希望预约老师指导机械肩甲与 PBR 材质的金属做旧层次。",
                Status = "confirmed",
                FeedbackConclusion = "已确认周四下午实训室现场+线上同屏批注辅导。"
            },
            new EduFeedbackAppointment
            {
                HomeworkId = hw2.Id,
                CourseId = courses[7].Id,
                StudentId = students[1].Id,
                PreferredTime = DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-dd") + " 10:00-10:30",
                TopicNote = "想请老师点评远景建筑的空气透视灰度关系。",
                Status = "requested"
            }
        );

        // 8. Notices
        db.Notices.AddRange(
            new SysNotice { Title = "【系统升级】数字绘画在线课程及实训平台 v2.6 正式上线", Content = "本次升级新增游戏美术/影视动画在线圈点批注、课程二维码手机端直达、五维教学评估 PDF 导出及 XP-Pen Deco Pro MW Gen2 数位板模拟联调模块。", NoticeType = "upgrade", CreatedBy = admin.Id, CreatedAt = DateTime.UtcNow.AddDays(-3) },
            new SysNotice { Title = "关于开展《PBR次世代角色课程》示范实训观摩的通知", Content = "请数字媒体学院、游戏美术教研室及影视动画实训班同学按计划完成第1、2重点演示课时（每课时≥30分钟）学习并提交工程包实训作业。", NoticeType = "announcement", CreatedBy = admin.Id, CreatedAt = DateTime.UtcNow.AddDays(-1) }
        );

        // 9. 90 Days of Simulated Telemetry (支持本周/上周/本月/上月/近三月筛选)
        var today = DateTime.UtcNow.Date;
        for (int d = 89; d >= 0; d--)
        {
            var dt = today.AddDays(-d);
            var wave = (int)(Math.Sin(d * 0.35) * 8 + 15);
            var isWeekend = dt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var factor = isWeekend ? 0.65 : 1.0;
            db.DailyMetrics.Add(new StatDailyMetric
            {
                StatDate = dt.ToString("yyyy-MM-dd"),
                LoginCount = Math.Max(8, (int)((28 + wave + rnd.Next(0, 12)) * factor)),
                ActiveLearnerCount = Math.Max(6, (int)((22 + wave + rnd.Next(0, 9)) * factor)),
                OnlineDurationMinutes = Math.Max(180, (int)((680 + wave * 25 + rnd.Next(40, 220)) * factor)),
                TrainingCount = d % 14 == 0 ? 1 : 0,
                ExamCount = d % 7 == 0 ? 2 : 0,
                ActivityCount = d % 5 == 0 ? 3 : 1
            });
        }

        // 10. 6 Hardware Kits Simulation (XP-Pen Deco Pro MW Gen2)
        for (int k = 1; k <= 6; k++)
        {
            db.HardwareDevices.Add(new HardwareDeviceSim
            {
                KitIndex = k,
                DeviceName = $"数字绘画实训室 #{k} 号实训包（含 11 片板 / 11 支笔）",
                Model = "XP-Pen Deco Pro MW Gen2",
                ActiveChannel = k % 3 == 0 ? "usb" : k % 2 == 0 ? "bt2" : "bt1",
                PressureLevel = 8192,
                SamplingRateK = 32,
                ReportRateRps = 300,
                TiltRangeDeg = 60,
                ActiveAreaMm = "260 x 140",
                TabletCountPerKit = 11,
                PenCountPerKit = 11,
                ShortcutPresetJson = JsonSerializer.Serialize(new
                {
                    dialLeft = "调整笔刷大小",
                    dialRight = "画布缩放/旋转",
                    keys = new[] { "切换显示映射", "开启精准模式", "启用径向菜单", "启用网格菜单", "撤销(Ctrl+Z)" }
                })
            });
        }

        await db.SaveChangesAsync();

        // 11. Compute 5D Student Evaluations
        foreach (var stu in students)
        {
            await EvaluationService.RecalculateAsync(db, stu.Id);
        }
    }

    private static (long size, string sha256) EnsureProjectPackZip(string fullPath, string packCode, string courseTitle, int packNum, string software, string ext)
    {
        if (!File.Exists(fullPath))
        {
            using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Create);

            var readme = zip.CreateEntry("README_工程使用说明.txt");
            using (var w = new StreamWriter(readme.Open(), Encoding.UTF8))
            {
                w.WriteLine($"工程包编号：{packCode}");
                w.WriteLine($"所属课程：{courseTitle}");
                w.WriteLine($"工程序号：第 {packNum} 套（每门课程不少于 4 套，全平台共 36 套）");
                w.WriteLine($"适配软件：{software}");
                w.WriteLine($"硬件适配建议：XP-Pen Deco Pro MW Gen2（8192级压感 / ±60°侧锋倾斜 / ≥300rps）");
                w.WriteLine("说明：当前为软件平台闭环验收轻量模拟工程包，正式交付时可替换为对应大体积原始源文件。");
            }

            var projEntry = zip.CreateEntry($"{packCode}_project_sample_{packNum}{ext}");
            using (var w = new StreamWriter(projEntry.Open(), Encoding.UTF8))
            {
                w.WriteLine(JsonSerializer.Serialize(new
                {
                    packCode,
                    courseTitle,
                    packNumber = packNum,
                    software,
                    canvasSize = "3840x2160",
                    dpi = 300,
                    layers = new[] { "LineArt_线稿层", "BaseColor_固有色层", "Shadow_二分阴影层", "Highlight_高光氛围层" },
                    simulated = true
                }, new JsonSerializerOptions { WriteIndented = true }));
            }
        }

        var bytes = File.ReadAllBytes(fullPath);
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return (bytes.LongLength, hash);
    }

    private static long EnsureTextDoc(string fullPath, string title, string desc)
    {
        if (!File.Exists(fullPath))
        {
            File.WriteAllText(fullPath, $"课程：{title}\n任务要求：{desc}\n", Encoding.UTF8);
        }
        return new FileInfo(fullPath).Length;
    }

    private static string CreateSampleArtworkSvgDataUri(string label, string bg, string c1, string c2)
    {
        var svg = $@"<svg xmlns='http://www.w3.org/2000/svg' width='960' height='540' viewBox='0 0 960 540'>
  <defs>
    <linearGradient id='g' x1='0' y1='0' x2='1' y2='1'>
      <stop offset='0%' stop-color='{bg}'/>
      <stop offset='100%' stop-color='#020617'/>
    </linearGradient>
    <radialGradient id='glow' cx='50%' cy='42%' r='45%'>
      <stop offset='0%' stop-color='{c1}' stop-opacity='0.55'/>
      <stop offset='100%' stop-color='{bg}' stop-opacity='0'/>
    </radialGradient>
  </defs>
  <rect width='960' height='540' fill='url(#g)'/>
  <rect width='960' height='540' fill='url(#glow)'/>
  <circle cx='480' cy='220' r='120' fill='none' stroke='{c1}' stroke-width='3' stroke-dasharray='12 6'/>
  <polygon points='480,95 570,295 390,295' fill='none' stroke='{c2}' stroke-width='4'/>
  <path d='M140,420 Q340,320 480,380 T820,350' fill='none' stroke='{c1}' stroke-width='5'/>
  <text x='480' y='475' text-anchor='middle' fill='#f8fafc' font-family='Microsoft YaHei,sans-serif' font-size='26'>{System.Security.SecurityElement.Escape(label)}</text>
</svg>";
        return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
    }
}
