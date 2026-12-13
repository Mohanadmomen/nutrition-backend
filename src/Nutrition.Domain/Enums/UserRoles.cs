namespace Nutrition.Domain.Enums;

public static class UserRoles
{
    public const string Patient = "Patient";
    public const string Doctor = "Doctor";
    public const string RestaurantOwner = "RestaurantOwner";
    public const string Admin = "Admin";

    public static readonly string[] All = [Patient, Doctor, RestaurantOwner, Admin];
}
