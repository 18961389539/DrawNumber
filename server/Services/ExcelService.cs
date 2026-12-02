using ClosedXML.Excel;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Services;

public record BatchImportResult(int CreatedCount, int UpdatedCount, int SkippedCount, List<string> Errors);

public class ExcelService
{
    public static void EnsureStudentTemplate(string templatePath)
    {
        if (File.Exists(templatePath)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(templatePath)!);
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("学生批量导入模板");
        ws.Cell(1, 1).Value = "邮箱地址";
        ws.Cell(1, 2).Value = "学生名";
        ws.Cell(1, 3).Value = "密码";
        ws.Cell(1, 4).Value = "学生权限";
        ws.Cell(1, 5).Value = "部门名称";

        ws.Cell(2, 1).Value = "demo_stu1@school.edu.cn";
        ws.Cell(2, 2).Value = "李明";
        ws.Cell(2, 3).Value = "Student123!";
        ws.Cell(2, 4).Value = "标准实训权限";
        ws.Cell(2, 5).Value = "数字媒体学院";

        ws.Cell(3, 1).Value = "demo_stu2@school.edu.cn";
        ws.Cell(3, 2).Value = "张雪";
        ws.Cell(3, 3).Value = "Student123!";
        ws.Cell(3, 4).Value = "高级实训权限";
        ws.Cell(3, 5).Value = "游戏美术教研室";

        var note = wb.Worksheets.Add("实例说明");
        note.Cell(1, 1).Value = "字段说明";
        note.Cell(1, 2).Value = "填写要求";
        note.Cell(2, 1).Value = "邮箱地址";
        note.Cell(2, 2).Value = "必填，唯一标识学生账号";
        note.Cell(3, 1).Value = "学生名";
        note.Cell(3, 2).Value = "必填，学生姓名";
        note.Cell(4, 1).Value = "密码";
        note.Cell(4, 2).Value = "必填（覆盖更新时可留空表示保留原密码）";
        note.Cell(5, 1).Value = "学生权限";
        note.Cell(5, 2).Value = "可选：标准实训权限 / 高级实训权限 / 旁听权限";
        note.Cell(6, 1).Value = "部门名称";
        note.Cell(6, 2).Value = "可选：数字媒体学院 / 游戏美术教研室 / 影视动画实训班";
        wb.SaveAs(templatePath);
    }

    public static async Task<BatchImportResult> ImportStudentsAsync(AppDbContext db, Stream excelStream, string conflictStrategy)
    {
        var created = 0;
        var updated = 0;
        var skipped = 0;
        var errors = new List<string>();

        using var wb = new XLWorkbook(excelStream);
        var ws = wb.Worksheets.First();
        var depts = await db.Departments.ToListAsync();
        var defaultDeptId = depts.FirstOrDefault()?.Id ?? 1;

        var rows = ws.RowsUsed().Skip(1);
        foreach (var row in rows)
        {
            var rowNum = row.RowNumber();
            var email = row.Cell(1).GetString().Trim();
            var name = row.Cell(2).GetString().Trim();
            var password = row.Cell(3).GetString().Trim();
            var permission = row.Cell(4).GetString().Trim();
            var deptName = row.Cell(5).GetString().Trim();

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(name))
            {
                errors.Add($"第 {rowNum} 行：邮箱地址或学生名为空，已跳过");
                continue;
            }

            var deptId = depts.FirstOrDefault(d => d.Name == deptName)?.Id ?? defaultDeptId;
            if (string.IsNullOrWhiteSpace(permission)) permission = "标准实训权限";

            var existing = await db.Users.FirstOrDefaultAsync(u => u.Email == email || u.Username == email);
            if (existing != null)
            {
                if (conflictStrategy == "overwrite")
                {
                    existing.DisplayName = name;
                    existing.StudentPermission = permission;
                    existing.DepartmentId = deptId;
                    if (!string.IsNullOrWhiteSpace(password))
                    {
                        existing.PasswordHash = PasswordHelper.Hash(password);
                    }
                    updated++;
                }
                else
                {
                    skipped++;
                }
            }
            else
            {
                var pwd = string.IsNullOrWhiteSpace(password) ? "Student123!" : password;
                var baseUsername = email.Contains('@') ? email.Split('@')[0] : email;
                var username = baseUsername;
                var suffix = 1;
                while (await db.Users.AnyAsync(u => u.Username == username))
                {
                    username = $"{baseUsername}_{suffix++}";
                }
                db.Users.Add(new SysUser
                {
                    Username = username,
                    Email = email,
                    DisplayName = name,
                    PasswordHash = PasswordHelper.Hash(pwd),
                    Role = "student",
                    StudentPermission = permission,
                    DepartmentId = deptId,
                    Bio = "通过教务批量导入注册的数字绘画实训学员",
                    CreatedAt = DateTime.UtcNow
                });
                created++;
            }
        }

        await db.SaveChangesAsync();
        return new BatchImportResult(created, updated, skipped, errors);
    }

    public static byte[] ExportDailyStatsExcel(List<StatDailyMetric> metrics)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("运维数据明细");
        ws.Cell(1, 1).Value = "统计日期";
        ws.Cell(1, 2).Value = "登录人数";
        ws.Cell(1, 3).Value = "学习人数";
        ws.Cell(1, 4).Value = "线上学习时长(分钟)";
        ws.Cell(1, 5).Value = "培训数";
        ws.Cell(1, 6).Value = "考试数";
        ws.Cell(1, 7).Value = "活动数";

        var row = 2;
        foreach (var m in metrics)
        {
            ws.Cell(row, 1).Value = m.StatDate;
            ws.Cell(row, 2).Value = m.LoginCount;
            ws.Cell(row, 3).Value = m.ActiveLearnerCount;
            ws.Cell(row, 4).Value = m.OnlineDurationMinutes;
            ws.Cell(row, 5).Value = m.TrainingCount;
            ws.Cell(row, 6).Value = m.ExamCount;
            ws.Cell(row, 7).Value = m.ActivityCount;
            row++;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
