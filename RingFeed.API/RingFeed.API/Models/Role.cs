namespace RingFeed.API.Models
{
    public class Role
    {
        public const string Admin = "Admin";

        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
    }
}
