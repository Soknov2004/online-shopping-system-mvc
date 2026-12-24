# Online Shopping System (ASP.NET Core MVC)

An academic ASP.NET Core 8 MVC online shopping application featuring a local-first checkout workflow (Cash on Delivery and KHR QR Code), session-based Cart and Buy Now modes, cart thumbnails, and Favorites quick actions.

## Key Features
- **Checkout & Payments:**
  - **Cash on Delivery (COD):** Places orders directly and redirects to the order receipt/details view.
  - **KHR QR Code:** Opens `Views/Orders/KhrQrPayment.cshtml` displaying `wwwroot/images/my-khqr.png`, with confirmation (`I have completed`) and automatic redirection to the receipt (`Orders/Details`).
- **Cart & Buy Now:** Session-backed `Group5_Cart` and `Group5_BuyNow` modes with product image thumbnails in `Views/Cart/Index.cshtml`.
- **Favorites:** Quick **Add to Cart**, **Buy Now**, and remove (`Toggle`) actions in `Views/Favorites/Index.cshtml`.
- **Order Management:** Order history and status/payment updates for administrators.

## Project Structure
- `Controllers/CartController.cs` — Session cart management and `BuyNow` action.
- `Controllers/OrdersController.cs` — Checkout, COD/KHR QR order creation, payment confirmation, and order details.
- `Views/Cart/Index.cshtml` — Cart table with thumbnails, quantity updates, and checkout link.
- `Views/Favorites/Index.cshtml` — Saved products grid with Add to Cart and Buy Now buttons.
- `Views/Orders/Checkout.cshtml` — Checkout form with COD and KHR QR options.
- `Views/Orders/KhrQrPayment.cshtml` — KHR QR payment screen and auto-receipt confirmation.
- `Views/Orders/Details.cshtml` — Order receipt and payment status view.
- `wwwroot/images/my-khqr.png` — Static KHR QR image.

## How to Run Locally
1. Ensure the .NET 8 SDK and configured database are available.
2. Open the solution in Visual Studio 2022 or run from the project root:
   ```bash
   dotnet restore
   dotnet build
   dotnet run

## Members Group 5                                                                                                                                                              
1. Sambath Soknov 
2. Heng Kimhouy 
3. Mai Sreyvin
4. Eng Sreynich 
5. Hoin Rei 
6. Phoeun Sreymouy
