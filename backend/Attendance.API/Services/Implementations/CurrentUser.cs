using Attendance.API.Services.Interfaces;

namespace Attendance.API.Services.Implementations;

/// <summary>Phase 1 has no authentication; every action is attributed to one demo account.</summary>
public class DemoCurrentUser : ICurrentUser
{
    public string Email => "admin@example.test";
}
