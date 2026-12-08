public class ClickEvent
{
    public int Id {get; set;}
    public required int UrlId {get; set;}
    public required DateTimeOffset ClickedAt {get; set;}
}