namespace Nutrition.Domain.Entities;

public class BookingMessage
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid SenderUserId { get; set; }
    public string SenderRole { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
