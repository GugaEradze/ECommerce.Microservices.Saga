namespace Inventory.API.Services
{
    public class DefaultStockChecker : IStockChecker
    {
        public bool IsProductAvailable(string productId, int quantity)
        {
            //todo : bazastan simulacia
            return productId != "bad_product";
        }
    }
}