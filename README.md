# ASP.NET Core MVC - Online Shopping System (Group 5)

## Project Description
An ASP.NET Core MVC web application for managing products, categories, shopping cart, and customer orders with MySQL database integration.

## Group 5 Members
1. **Sambath Soknov** (Team Lead, Database Setup & Shopping Cart)
2. **Heng Kimhouy** (Category CRUD & MVC Architecture)
3. **Mai Sreyvin** (Product CRUD & Image Upload)
4. **Eng Sreynich** (Storefront, Search & Category Filtering)
5. **Hoin Rei** (Checkout & Order Processing)
6. **Phoeun Sreymouy** (Admin Dashboard & Order History)

## Technologies Used
- **Language:** C#
- **Framework:** ASP.NET Core MVC (.NET 8.0)
- **ORM:** Entity Framework Core 9.0
- **Database:** MySQL (XAMPP)
- **Frontend:** HTML5, CSS3, Bootstrap 5

## Database & Project Setup Instructions
1. Clone this repository to your local machine.
2. Open **XAMPP Control Panel**, start **Apache** and **MySQL**, and create an empty database named `onlineshoppingdb` in phpMyAdmin.
3. Open `appsettings.json` and update `ConnectionStrings:DefaultConnection` with your local MySQL credentials:
   ```json
   "DefaultConnection": "Server=localhost;Port=3306;Database=onlineshoppingdb;User=root;Password=;"