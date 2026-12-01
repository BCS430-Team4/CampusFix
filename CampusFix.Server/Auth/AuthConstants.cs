namespace CampusFix.Server.Auth;

public static class Roles
{
    public const string User = "User";
    public const string Technician = "Technician";
    public const string Admin = "Admin";

    public static readonly string[] All = [User, Technician, Admin];
}

public static class Policies
{
    public const string RequireUser = "RequireUser";
    public const string RequireTechnician = "RequireTechnician";
    public const string RequireAdmin = "RequireAdmin";
}
