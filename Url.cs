public class Url
{
    public int Id { get; set; }
    public required string Address { get; set; }
    public required string Code { get; set; }
    public List<ClickEvent> ClickEvents {get; } = [];
}