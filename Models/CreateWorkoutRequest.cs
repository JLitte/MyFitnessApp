namespace Fitness.Api.Models
{
    public class CreateWorkoutRequest
    {
        public DateTime Date { get; set; } = DateTime.Now;
        public string ExerciseType { get; set; } = "";
        public int DurationMinutes { get; set; }
        public string Notes { get; set; } = "";
    }
}
