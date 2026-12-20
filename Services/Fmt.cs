namespace TaskApp.Services;

public static class Fmt
{
    public static string Label(this string s) => s switch
    {
        "InProgress" => "In progress",
        "InReview" => "In review",
        "TeamLead" => "Team lead",
        _ => s
    };
}