namespace Nutrition.Domain.Entities;

public class RestaurantMenuItem
{
    public Guid Id { get; set; }
    public Guid RestaurantId { get; set; }
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public int Calories { get; set; }
    public int ProteinG { get; set; }
    public int CarbsG { get; set; }
    public int FatG { get; set; }
    public decimal PriceEgp { get; set; }
    public bool IsActive { get; set; } = true;
}
