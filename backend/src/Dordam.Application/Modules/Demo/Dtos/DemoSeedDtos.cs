namespace Dordam.Application.Modules.Demo.Dtos;

public class DemoSeedResponse
{
    /// <summary>True when the demo post already existed and nothing new was created.</summary>
    public bool AlreadySeeded { get; set; }

    public Guid PostId { get; set; }

    public int CommentsCreated { get; set; }
}
