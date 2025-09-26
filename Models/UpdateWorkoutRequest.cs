namespace Fitness.Api.Models
{
    public class UpdateWorkoutRequest
    {
        public DateTime Date { get; set; }
        public string ExerciseType { get; set; } = "";
        public int DurationMinutes { get; set; }
        public string Notes { get; set; } = "";
    }
}
