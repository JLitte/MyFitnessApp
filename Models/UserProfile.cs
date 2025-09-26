namespace Fitness.Api.Models
{
    public class UserProfile
    {
        public string Id { get; set; } = "";
        public string UserName { get; set; } = "";
        public string Email { get; set; } = "";
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public decimal? WeightKg { get; set; }
        public decimal? HeightCm { get; set; }
    }
}
