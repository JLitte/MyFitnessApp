using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MyFitnessApp.Models
{
    public class Workout
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public string ExerciseType { get; set; } = "";
        public int DurationMinutes { get; set; }
        public string Notes { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }
}
