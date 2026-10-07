namespace PersonalFinanceManager.Data;

public class Account
{
    public int Id {get; set;}
    public string Name { get; set; } =null!;
    public string? Description {get; set;} //null
    public decimal Balance {get; set;}
}