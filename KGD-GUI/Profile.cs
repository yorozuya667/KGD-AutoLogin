using System;

namespace KGD_GUI;

public record Profile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;      // <-- не null
    public string P12Path { get; set; } = string.Empty;   // <-- не null
    public bool Remember { get; set; }
    public byte[]? Secret { get; set; }
}
