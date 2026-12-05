using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskManager.Entities
{
    [Table("Users")]
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(64)]
        public string Login { get; set; } = string.Empty;

        /// <summary>BCrypt-хеш пароля, никогда не хранит открытый текст.</summary>
        [Required, MaxLength(255)]
        public string Password { get; set; } = string.Empty;
        public string Role { get; set; } = "user";
        public string? RefreshToken { get; set; }
        
        public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
    }
}
