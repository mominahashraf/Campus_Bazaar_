using System.Text.RegularExpressions;
namespace Campus_Bazaar_v1.Services;
public static class RegistrationNumbers
{
    public static string Normalize(string? input)
    {
        var text=(input??"").Trim().ToUpperInvariant();
        var compact=Regex.Replace(text,@"[\s_\-]+","");
        var match=Regex.Match(compact,@"^(\d{4})(?:BS)?([A-Z]{2,4})(\d{1,6})$");
        if(match.Success && int.TryParse(match.Groups[3].Value,out var roll))
            return $"{match.Groups[1].Value}-{DepartmentCodeHelper.NormalizeCode(match.Groups[2].Value)}-{roll}";
        return text;
    }
}
