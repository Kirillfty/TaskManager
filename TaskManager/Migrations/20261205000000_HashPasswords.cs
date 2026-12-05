using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using TaskManager;

#nullable disable

namespace TaskManager.Migrations
{
    /// <summary>
    /// Хеширование паролей (BCrypt). Колонка Password остаётся text —
    /// туда пишется BCrypt-хеш. Существующие пароли хешируются в Program.cs
    /// при старте, т.к. в миграции нет доступа к BCrypt-соли.
    /// </summary>
    public partial class HashPasswords : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Расширяем колонку под 60-символьный BCrypt-хеш
            migrationBuilder.AlterColumn<string>(
                name: "Password",
                table: "Users",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            // Логин должен быть уникален — GetByLogin ожидает единственного пользователя
            migrationBuilder.CreateIndex(
                name: "IX_Users_Login",
                table: "Users",
                column: "Login",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_Login",
                table: "Users");

            migrationBuilder.AlterColumn<string>(
                name: "Password",
                table: "Users",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255);
        }

    }
}
