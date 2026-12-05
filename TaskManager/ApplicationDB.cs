using Microsoft.EntityFrameworkCore;
using TaskManager.Entities;

namespace TaskManager
{
    public class ApplicationDB : DbContext
    {
        public ApplicationDB(DbContextOptions<ApplicationDB> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<TaskItem> Tasks { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            
            modelBuilder.Entity<TaskItem>().HasKey(t => t.Id);

            modelBuilder.Entity<TaskItem>()
                .HasOne(t => t.user)
                .WithMany(u => u.Tasks)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Логин уникален — иначе GetByLogin может вернуть не того пользователя
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Login)
                .IsUnique();

            base.OnModelCreating(modelBuilder);
        }
    }
}