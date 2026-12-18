namespace Nutrition.Domain.Entities;

public class PatientFavoriteDoctor
{
    public Guid PatientId { get; set; }
    public Guid DoctorId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
