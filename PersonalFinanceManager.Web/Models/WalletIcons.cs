using PersonalFinanceManager.Data;

namespace PersonalFinanceManager.Web.Models;

// Icon file (wwwroot/images/icons/<name>.svg) per wallet type, from the design's Accounts board
public static class WalletIcons
{
    public static string For(WalletType type) => type switch
    {
        WalletType.Bank => "bank",
        WalletType.Savings => "piggy",
        WalletType.Card => "card",
        _ => "cash"
    };
}
