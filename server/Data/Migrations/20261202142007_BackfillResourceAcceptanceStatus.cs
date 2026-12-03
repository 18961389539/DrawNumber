using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DigitalPainting.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class BackfillResourceAcceptanceStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 升级已有数据库时为资源补上验收状态：内置演示包标记为模拟资源，其余标记为待验收。
            migrationBuilder.Sql(
                """
                UPDATE "ResourceFiles"
                SET "AcceptanceStatus" = CASE
                    WHEN "PackCode" LIKE 'RES-%' OR "PackCode" LIKE 'DOC-%' THEN '模拟资源'
                    ELSE '待验收'
                END
                WHERE "AcceptanceStatus" = '';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
