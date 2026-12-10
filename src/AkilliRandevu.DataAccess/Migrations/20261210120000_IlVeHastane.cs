using System;
using AkilliRandevu.DataAccess.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AkilliRandevu.DataAccess.Migrations
{
    /// <summary>
    /// Randevuda il seçimi: Hastaneler tablosu (ad + il) ve Doktorlar.HastaneId. Elle yazıldı; CI'da model uyumu doğrulanır.
    /// Mevcut doktorlar varsayılan olarak 1 numaralı hastaneye bağlanır, ardından örnek veriye göre güncellenir.
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261210120000_IlVeHastane")]
    public partial class IlVeHastane : Migration
    {
        private static readonly DateTime T0 = new DateTime(2026, 10, 1, 8, 0, 0, 0, DateTimeKind.Utc);

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Hastaneler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Il = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hastaneler", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Hastaneler",
                columns: new[] { "Id", "Ad", "Il", "OlusturmaTarihi" },
                values: new object[,]
                {
                    { 1, "Bingöl Merkez Polikliniği", "Bingöl", T0 },
                    { 2, "Elazığ Şehir Polikliniği", "Elazığ", T0 },
                    { 3, "Diyarbakır Bağlar Polikliniği", "Diyarbakır", T0 }
                });

            migrationBuilder.AddColumn<int>(
                name: "HastaneId",
                table: "Doktorlar",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            int[] hastaneler = [1, 2, 1, 2, 1, 1, 2, 1, 3, 3];
            for (int i = 0; i < hastaneler.Length; i++)
            {
                migrationBuilder.UpdateData(
                    table: "Doktorlar",
                    keyColumn: "Id",
                    keyValue: i + 1,
                    column: "HastaneId",
                    value: hastaneler[i]);
            }

            migrationBuilder.CreateIndex(
                name: "IX_Hastaneler_Il",
                table: "Hastaneler",
                column: "Il");

            migrationBuilder.CreateIndex(
                name: "IX_Doktorlar_HastaneId",
                table: "Doktorlar",
                column: "HastaneId");

            migrationBuilder.AddForeignKey(
                name: "FK_Doktorlar_Hastaneler_HastaneId",
                table: "Doktorlar",
                column: "HastaneId",
                principalTable: "Hastaneler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Doktorlar_Hastaneler_HastaneId",
                table: "Doktorlar");

            migrationBuilder.DropIndex(
                name: "IX_Doktorlar_HastaneId",
                table: "Doktorlar");

            migrationBuilder.DropColumn(
                name: "HastaneId",
                table: "Doktorlar");

            migrationBuilder.DropTable(
                name: "Hastaneler");
        }
    }
}
