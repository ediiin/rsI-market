using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Finance;
using Market.Domain.Entities.Sales;
using Market.Domain.Entities.Identity;

namespace Market.Infrastructure.Database.Seeders;

/// <summary>
/// Dynamic seeder koji se pokreće u runtime-u,
/// obično pri startu aplikacije (npr. u Program.cs).
/// Koristi se za unos demo/test podataka koji nisu dio migracije.
/// </summary>
public static class DynamicDataSeeder
{
    /// <summary>
    /// Demo kupci kojima pripadaju seed narudžbe.
    /// </summary>
    private static readonly string[] CustomerEmails =
    [
        "nina.bijedic@email.com",
        "iris.memic@email.com",
        "azra.smajic@email.com"
    ];

    private const string DemoBuyerEmail = "edin@market.local";

    public static async Task SeedAsync(DatabaseContext context)
    {
        // Šema baze se ne kreira ovdje: DatabaseInitializer prije seed-a pokreće migracije
        // (SQL Server) ili EnsureCreated (InMemory baza u testovima).

        await SeedProductCategoriesAsync(context);
        await SeedUsersAsync(context);
        await SeedProductsAsync(context);
        await SeedProductSpecificationsAsync(context);
        await SeedProductVariantsAsync(context);
        await SeedProductVariantAttributesAsync(context);
        await SeedProductVariantStockAsync(context);
        await SeedTagsAsync(context);
        await SeedDiscountsAsync(context);
        await SeedUserAddressesAsync(context);
        await SeedOrdersAsync(context);
        await SeedDemoBuyerAsync(context);
        await SeedPaymentsAsync(context);
        await SeedReviewsAsync(context);
        await SeedReviewReactionsAsync(context);
        await SeedFavoritesAsync(context);
        await SeedCartAsync(context);
        await SeedBuybackAsync(context);
        await SeedB2BQuotesAsync(context);
        await SeedPromotionsAsync(context);
        await SeedExchangeRatesAsync(context);
        await SeedDemoSalesAsync(context);
    }

    private static async Task SeedProductCategoriesAsync(DatabaseContext context)
    {
        if (!await context.ProductCategories.AnyAsync())
        {
            context.ProductCategories.AddRange(
                new ProductCategoryEntity
                {
                    Name = "Računari",
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow
                },
                new ProductCategoryEntity
                {
                    Name = "Mobilni uređaji",
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow
                },
                new ProductCategoryEntity
                {
                    Name = "Periferija",
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow
                },
                new ProductCategoryEntity
                {
                    Name = "Komponente",
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow
                },
                new ProductCategoryEntity
                {
                    Name = "Audio oprema",
                    IsEnabled = false,
                    CreatedAtUtc = DateTime.UtcNow
                }
            );
            await context.SaveChangesAsync();

            // Subcategories (second level): ParentCategoryId points to a main category saved above.
            var komponente = await context.ProductCategories.FirstAsync(c => c.Name == "Komponente");
            var periferija = await context.ProductCategories.FirstAsync(c => c.Name == "Periferija");
            var namjestaj = new ProductCategoryEntity { Name = "Gaming namještaj", IsEnabled = true, CreatedAtUtc = DateTime.UtcNow };
            context.ProductCategories.Add(namjestaj);
            await context.SaveChangesAsync();

            context.ProductCategories.AddRange(
                new ProductCategoryEntity { Name = "Procesori", ParentCategoryId = komponente.Id, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow },
                new ProductCategoryEntity { Name = "Grafičke kartice", ParentCategoryId = komponente.Id, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow },
                new ProductCategoryEntity { Name = "RAM", ParentCategoryId = komponente.Id, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow },
                new ProductCategoryEntity { Name = "SSD", ParentCategoryId = komponente.Id, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow },
                new ProductCategoryEntity { Name = "Miševi", ParentCategoryId = periferija.Id, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow },
                new ProductCategoryEntity { Name = "Tastature", ParentCategoryId = periferija.Id, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow },
                new ProductCategoryEntity { Name = "Monitori", ParentCategoryId = periferija.Id, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow },
                new ProductCategoryEntity { Name = "Gaming stolice", ParentCategoryId = namjestaj.Id, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow }
            );
            await context.SaveChangesAsync();
            Console.WriteLine("✅ Dynamic seed: product categories added.");
        }
    }

    /// <summary>
    /// Kreira demo korisnike ako ih još nema u bazi.
    /// Uloge i IsEnabled se postavljaju eksplicitno (baza nema default vrijednosti za njih).
    /// </summary>
    private static async Task SeedUsersAsync(DatabaseContext context)
    {
        if (await context.Users.AnyAsync())
            return;

        var hasher = new PasswordHasher<MarketUserEntity>();

        var admin = new MarketUserEntity
        {
            Firstname = "Admin",
            Lastname = "Market",
            Email = "admin@market.local",
            PasswordHash = hasher.HashPassword(null!, "Admin123!"),
            Address = "Maršala Tita 1",
            City = "Sarajevo",
            IsAdmin = true,
            IsManager = false,
            IsEmployee = false,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var manager = new MarketUserEntity
        {
            Firstname = "Manager",
            Lastname = "Market",
            Email = "manager@market.local",
            PasswordHash = hasher.HashPassword(null!, "Manager123!"),
            Address = "Ferhadija 12",
            City = "Sarajevo",
            IsAdmin = false,
            IsManager = true,
            IsEmployee = false,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var employee = new MarketUserEntity
        {
            Firstname = "Employee",
            Lastname = "Market",
            Email = "employee@market.local",
            PasswordHash = hasher.HashPassword(null!, "Employee123!"),
            Address = "Kralja Tvrtka 5",
            City = "Zenica",
            IsAdmin = false,
            IsManager = false,
            IsEmployee = true,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var dummyForSwagger = new MarketUserEntity
        {
            Firstname = "Swagger",
            Lastname = "Demo",
            Email = "string",
            PasswordHash = hasher.HashPassword(null!, "string"),
            Address = "Zmaja od Bosne 8",
            City = "Sarajevo",
            IsAdmin = false,
            IsManager = false,
            IsEmployee = true,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var dummyForTests = new MarketUserEntity
        {
            Firstname = "Test",
            Lastname = "User",
            Email = "test",
            PasswordHash = hasher.HashPassword(null!, "test123"),
            Address = "Titova 3",
            City = "Tuzla",
            IsAdmin = false,
            IsManager = false,
            IsEmployee = true,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        // Demo customers for orders
        var customer1 = new MarketUserEntity
        {
            Firstname = "Nina",
            Lastname = "Bijedić",
            Email = "nina.bijedic@email.com",
            PasswordHash = hasher.HashPassword(null!, "Customer123!"),
            Address = "Bulevar Meše Selimovića 15",
            City = "Sarajevo",
            IsAdmin = false,
            IsManager = false,
            IsEmployee = false,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-30)
        };

        var customer2 = new MarketUserEntity
        {
            Firstname = "Iris",
            Lastname = "Memić",
            Email = "iris.memic@email.com",
            PasswordHash = hasher.HashPassword(null!, "Customer123!"),
            Address = "Kneza Domagoja 22",
            City = "Mostar",
            IsAdmin = false,
            IsManager = false,
            IsEmployee = false,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-25)
        };

        var customer3 = new MarketUserEntity
        {
            Firstname = "Azra",
            Lastname = "Smajić",
            Email = "azra.smajic@email.com",
            PasswordHash = hasher.HashPassword(null!, "Customer123!"),
            Address = "Trg slobode 4",
            City = "Tuzla",
            IsAdmin = false,
            IsManager = false,
            IsEmployee = false,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-20)
        };

        context.Users.AddRange(
            admin,
            manager,
            employee,
            dummyForSwagger,
            dummyForTests,
            customer1,
            customer2,
            customer3
        );

        await context.SaveChangesAsync();
        Console.WriteLine("✅ Dynamic seed: demo users added.");
    }

    /// <summary>
    /// Kreira demo proizvode ako ih još nema u bazi.
    /// </summary>
    private static async Task SeedProductsAsync(DatabaseContext context)
    {
        if (await context.Products.AnyAsync())
            return;

        // Učitaj kategorije
        var categories = await context.ProductCategories
            .Where(c => c.IsEnabled)
            .ToListAsync();

        if (!categories.Any())
        {
            Console.WriteLine("⚠️  No categories found. Skipping product seed.");
            return;
        }

        var racunariCat = categories.FirstOrDefault(c => c.Name.Contains("Računari"));
        var mobilniCat = categories.FirstOrDefault(c => c.Name.Contains("Mobilni"));
        var periferijaCat = categories.FirstOrDefault(c => c.Name.Contains("Periferija"));
        var komponenteCat = categories.FirstOrDefault(c => c.Name.Contains("Komponente"));

        // Subcategories (if they are missing, e.g. in an older database, the product goes to the main category).
        var procesoriCat = categories.FirstOrDefault(c => c.Name == "Procesori");
        var graficheCat = categories.FirstOrDefault(c => c.Name == "Grafičke kartice");
        var ramCat = categories.FirstOrDefault(c => c.Name == "RAM");
        var ssdCat = categories.FirstOrDefault(c => c.Name == "SSD");
        var misCat = categories.FirstOrDefault(c => c.Name == "Miševi");
        var tastatureCat = categories.FirstOrDefault(c => c.Name == "Tastature");
        var monitoriCat = categories.FirstOrDefault(c => c.Name == "Monitori");

        var products = new List<ProductEntity>();

        // Računari
        if (racunariCat != null)
        {
            products.AddRange(new[]
            {
                new ProductEntity
                {
                    Name = "Lenovo ThinkPad X1 Carbon Gen 11",
                    Brand = "Lenovo",
                    Sku = "SKU-0001",
                    WarrantyMonths = 24,
                    Description = "14\" FHD+ IPS, Intel i7-1365U, 16GB RAM, 512GB SSD, Windows 11 Pro",
                    Price = 2899.00m,
                    StockQuantity = 15,
                    CategoryId = racunariCat.Id,
                    Platform = ProductPlatform.PC,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-20)
                },
                new ProductEntity
                {
                    Name = "Dell XPS 15 9530",
                    Brand = "Dell",
                    Sku = "SKU-0002",
                    WarrantyMonths = 24,
                    Description = "15.6\" 4K OLED Touch, Intel i9-13900H, 32GB RAM, 1TB SSD, RTX 4070",
                    Price = 3499.00m,
                    StockQuantity = 8,
                    CategoryId = racunariCat.Id,
                    Platform = ProductPlatform.PC,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-18)
                },
                new ProductEntity
                {
                    Name = "HP Pavilion Gaming Desktop",
                    Brand = "HP",
                    Sku = "SKU-0003",
                    WarrantyMonths = 24,
                    Description = "AMD Ryzen 7 5700G, 16GB RAM, 512GB SSD, RTX 3060 Ti, Windows 11",
                    Price = 1899.00m,
                    StockQuantity = 12,
                    CategoryId = racunariCat.Id,
                    Platform = ProductPlatform.PC,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-15)
                },
                new ProductEntity
                {
                    Name = "ASUS ROG Zephyrus G14",
                    Brand = "ASUS",
                    Sku = "SKU-0004",
                    WarrantyMonths = 24,
                    Description = "14\" QHD 165Hz, AMD Ryzen 9 7940HS, 32GB RAM, 1TB SSD, RTX 4060",
                    Price = 2699.00m,
                    StockQuantity = 6,
                    CategoryId = racunariCat.Id,
                    Platform = ProductPlatform.PC,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-12)
                }
            });
        }

        // Mobilni uređaji
        if (mobilniCat != null)
        {
            products.AddRange(new[]
            {
                new ProductEntity
                {
                    Name = "Samsung Galaxy S24 Ultra",
                    Brand = "Samsung",
                    Sku = "SKU-0005",
                    WarrantyMonths = 24,
                    Description = "6.8\" AMOLED 2X, 12GB RAM, 512GB, Snapdragon 8 Gen 3, S Pen",
                    Price = 1699.00m,
                    StockQuantity = 25,
                    CategoryId = mobilniCat.Id,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-10)
                },
                new ProductEntity
                {
                    Name = "Apple iPhone 15 Pro Max",
                    Brand = "Apple",
                    Sku = "SKU-0006",
                    WarrantyMonths = 24,
                    Description = "6.7\" Super Retina XDR, A17 Pro, 256GB, Titanium Design",
                    Price = 1899.00m,
                    StockQuantity = 18,
                    CategoryId = mobilniCat.Id,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-9)
                },
                new ProductEntity
                {
                    Name = "Google Pixel 8 Pro",
                    Brand = "Google",
                    Sku = "SKU-0007",
                    WarrantyMonths = 24,
                    Description = "6.7\" LTPO OLED, Google Tensor G3, 12GB RAM, 256GB",
                    Price = 1299.00m,
                    StockQuantity = 20,
                    CategoryId = mobilniCat.Id,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-8)
                },
                new ProductEntity
                {
                    Name = "Xiaomi 14 Pro",
                    Brand = "Xiaomi",
                    Sku = "SKU-0008",
                    WarrantyMonths = 24,
                    Description = "6.73\" AMOLED, Snapdragon 8 Gen 3, 12GB RAM, 512GB, Leica Camera",
                    Price = 1099.00m,
                    StockQuantity = 30,
                    CategoryId = mobilniCat.Id,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-7)
                }
            });
        }

        // Periferija
        if (periferijaCat != null)
        {
            products.AddRange(new[]
            {
                new ProductEntity
                {
                    Name = "Logitech MX Master 3S",
                    Brand = "Logitech",
                    Sku = "SKU-0009",
                    WarrantyMonths = 24,
                    Description = "Wireless Performance Mouse, 8K DPI, USB-C, Bluetooth",
                    Price = 149.00m,
                    StockQuantity = 50,
                    CategoryId = (misCat ?? periferijaCat).Id,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-6)
                },
                new ProductEntity
                {
                    Name = "Keychron K8 Pro Mechanical Keyboard",
                    Brand = "Keychron",
                    Sku = "SKU-0010",
                    WarrantyMonths = 24,
                    Description = "Wireless TKL, Hot-swappable, RGB Backlight, Gateron Switch",
                    Price = 189.00m,
                    StockQuantity = 35,
                    CategoryId = (tastatureCat ?? periferijaCat).Id,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-5)
                },
                new ProductEntity
                {
                    Name = "Dell UltraSharp U2723DE",
                    Brand = "Dell",
                    Sku = "SKU-0011",
                    WarrantyMonths = 24,
                    Description = "27\" QHD IPS Monitor, USB-C Hub, 90W Power Delivery",
                    Price = 749.00m,
                    StockQuantity = 22,
                    CategoryId = (monitoriCat ?? periferijaCat).Id,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-4)
                },
                new ProductEntity
                {
                    Name = "Blue Yeti USB Microphone",
                    Brand = "Blue",
                    Sku = "SKU-0012",
                    WarrantyMonths = 24,
                    Description = "Professional USB Condenser Microphone, Multiple Patterns",
                    Price = 169.00m,
                    StockQuantity = 40,
                    CategoryId = periferijaCat.Id,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-3)
                }
            });
        }

        // Komponente
        if (komponenteCat != null)
        {
            products.AddRange(new[]
            {
                new ProductEntity
                {
                    Name = "AMD Ryzen 9 7950X",
                    Brand = "AMD",
                    Sku = "SKU-0013",
                    WarrantyMonths = 24,
                    Description = "16-Core, 32-Thread Desktop Processor, 5.7 GHz Max Boost",
                    Price = 899.00m,
                    StockQuantity = 15,
                    CategoryId = (procesoriCat ?? komponenteCat).Id,
                    Platform = ProductPlatform.PC,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-2)
                },
                new ProductEntity
                {
                    Name = "NVIDIA GeForce RTX 4080",
                    Brand = "NVIDIA",
                    Sku = "SKU-0014",
                    WarrantyMonths = 24,
                    Description = "16GB GDDR6X, Ray Tracing, DLSS 3, Ada Lovelace Architecture",
                    Price = 1899.00m,
                    StockQuantity = 10,
                    CategoryId = (graficheCat ?? komponenteCat).Id,
                    Platform = ProductPlatform.PC,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-1)
                },
                new ProductEntity
                {
                    Name = "Corsair Vengeance DDR5 32GB",
                    Brand = "Corsair",
                    Sku = "SKU-0015",
                    WarrantyMonths = 24,
                    Description = "2x16GB DDR5-6000 CL30, Intel XMP 3.0, AMD EXPO",
                    Price = 249.00m,
                    StockQuantity = 45,
                    CategoryId = (ramCat ?? komponenteCat).Id,
                    Platform = ProductPlatform.PC,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow
                },
                new ProductEntity
                {
                    Name = "Samsung 990 PRO NVMe SSD 2TB",
                    Brand = "Samsung",
                    Sku = "SKU-0016",
                    WarrantyMonths = 24,
                    Description = "PCIe 4.0, 7450/6900 MB/s Read/Write, V-NAND Technology",
                    Price = 299.00m,
                    StockQuantity = 38,
                    CategoryId = (ssdCat ?? komponenteCat).Id,
                    Platform = ProductPlatform.PC,
                    IsEnabled = true,
                    CreatedAtUtc = DateTime.UtcNow
                }
            });
        }

                // Used products (e.g. bought back from customers)
        if (mobilniCat != null)
        {
            products.Add(new ProductEntity
            {
                Name = "Apple iPhone 13 128GB (polovan)",
                Description = "6.1\" Super Retina XDR, A15 Bionic, baterija 86%, sitne ogrebotine na okviru",
                Brand = "Apple",
                Sku = "SKU-U-0001",
                Condition = ProductCondition.Used,
                ConditionGrade = 4,
                WarrantyMonths = 6,
                Price = 649.00m,
                StockQuantity = 1,
                CategoryId = mobilniCat.Id,
                IsEnabled = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-1)
            });
        }

        if (komponenteCat != null)
        {
            products.Add(new ProductEntity
            {
                Name = "NVIDIA GeForce RTX 3070 (polovna)",
                Description = "8GB GDDR6, korištena za gaming, bez originalne kutije",
                Brand = "NVIDIA",
                Sku = "SKU-U-0002",
                Condition = ProductCondition.Used,
                ConditionGrade = 3,
                Platform = ProductPlatform.PC,
                WarrantyMonths = 3,
                Price = 450.00m,
                StockQuantity = 1,
                CategoryId = (graficheCat ?? komponenteCat).Id,
                IsEnabled = true,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        context.Products.AddRange(products);

        // Starting stock of every seeded product is its first stock movement (same as creating a product).
        foreach (var product in products.Where(p => p.StockQuantity > 0))
        {
            context.StockMovements.Add(new StockMovementEntity
            {
                Product = product,
                Type = StockMovementType.Initial,
                Quantity = product.StockQuantity,
                StockAfter = product.StockQuantity,
                CreatedAtUtc = product.CreatedAtUtc
            });
        }

        await context.SaveChangesAsync();

        Console.WriteLine($"✅ Dynamic seed: {products.Count} products added.");
    }

    /// <summary>
    /// Adds technical specifications to a few demo products if there are none in the database yet.
    /// Products are found by name, so an existing database gets them too.
    /// </summary>
    private static async Task SeedProductSpecificationsAsync(DatabaseContext context)
    {
        if (await context.ProductSpecifications.AnyAsync())
            return;

        (string ProductName, string Name, string Value)[] specifications =
        [
            ("AMD Ryzen 9 7950X", "Broj jezgri", "16"),
            ("AMD Ryzen 9 7950X", "Broj niti", "32"),
            ("AMD Ryzen 9 7950X", "Maksimalni takt", "5.7 GHz"),
            ("AMD Ryzen 9 7950X", "Podnožje", "AM5"),

            ("NVIDIA GeForce RTX 4080", "Memorija", "16 GB"),
            ("NVIDIA GeForce RTX 4080", "Tip memorije", "GDDR6X"),
            ("NVIDIA GeForce RTX 4080", "Arhitektura", "Ada Lovelace"),

            ("Corsair Vengeance DDR5 32GB", "Kapacitet", "32 GB (2x16 GB)"),
            ("Corsair Vengeance DDR5 32GB", "Tip", "DDR5"),
            ("Corsair Vengeance DDR5 32GB", "Brzina", "6000 MT/s"),
            ("Corsair Vengeance DDR5 32GB", "Latencija", "CL30"),

            ("Samsung 990 PRO NVMe SSD 2TB", "Kapacitet", "2 TB"),
            ("Samsung 990 PRO NVMe SSD 2TB", "Interfejs", "PCIe 4.0 NVMe"),
            ("Samsung 990 PRO NVMe SSD 2TB", "Brzina čitanja", "7450 MB/s"),
            ("Samsung 990 PRO NVMe SSD 2TB", "Brzina pisanja", "6900 MB/s"),

            ("Dell UltraSharp U2723DE", "Dijagonala", "27\""),
            ("Dell UltraSharp U2723DE", "Rezolucija", "2560x1440 (QHD)"),
            ("Dell UltraSharp U2723DE", "Tip panela", "IPS")
        ];

        var productIds = await context.Products
            .ToDictionaryAsync(p => p.Name, p => p.Id);

        foreach (var specification in specifications)
        {
            // A demo product could have been renamed or deleted in an existing database.
            if (!productIds.TryGetValue(specification.ProductName, out var productId))
                continue;

            context.ProductSpecifications.Add(new ProductSpecificationEntity
            {
                ProductId = productId,
                Name = specification.Name,
                Value = specification.Value
            });
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: product specifications added.");
    }

    /// <summary>
    /// Demo options of two products: storage size (different prices) and colour (the same price).
    /// Runs only while there are no options.
    /// </summary>
    private static async Task SeedProductVariantsAsync(DatabaseContext context)
    {
        if (await context.ProductVariants.AnyAsync())
            return;

        (string ProductName, string Name, string Sku, decimal Price, bool IsEnabled)[] variants =
        [
            ("Apple iPhone 15 Pro Max", "256 GB", "IP15PM-256", 1899.00m, true),
            ("Apple iPhone 15 Pro Max", "512 GB", "IP15PM-512", 2149.00m, true),
            ("Apple iPhone 15 Pro Max", "1 TB", "IP15PM-1TB", 2399.00m, false), // not sold at the moment

            ("Keychron K8 Pro Mechanical Keyboard", "Crna", "K8PRO-BLACK", 189.00m, true),
            ("Keychron K8 Pro Mechanical Keyboard", "Bijela", "K8PRO-WHITE", 189.00m, true)
        ];

        var productIds = await context.Products
            .ToDictionaryAsync(p => p.Name, p => p.Id);

        foreach (var variant in variants)
        {
            // A demo product could have been renamed or deleted in an existing database.
            if (!productIds.TryGetValue(variant.ProductName, out var productId))
                continue;

            context.ProductVariants.Add(new ProductVariantEntity
            {
                ProductId = productId,
                Name = variant.Name,
                Sku = variant.Sku,
                Price = variant.Price,
                IsEnabled = variant.IsEnabled
            });
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: product variants added.");
    }

    /// <summary>
    /// Attributes of the demo options, found by SKU. Runs only while there are no attributes.
    /// </summary>
    private static async Task SeedProductVariantAttributesAsync(DatabaseContext context)
    {
        if (await context.ProductVariantAttributes.AnyAsync())
            return;

        (string VariantSku, string Name, string Value)[] attributes =
        [
            ("IP15PM-256", "Memorija", "256 GB"),
            ("IP15PM-512", "Memorija", "512 GB"),
            ("IP15PM-1TB", "Memorija", "1 TB"),
            ("K8PRO-BLACK", "Boja", "Crna"),
            ("K8PRO-WHITE", "Boja", "Bijela")
        ];

        var variantIds = await context.ProductVariants
            .ToDictionaryAsync(v => v.Sku, v => v.Id);

        foreach (var attribute in attributes)
        {
            // A demo option could have been changed or deleted in an existing database.
            if (!variantIds.TryGetValue(attribute.VariantSku, out var variantId))
                continue;

            context.ProductVariantAttributes.Add(new ProductVariantAttributeEntity
            {
                ProductVariantId = variantId,
                Name = attribute.Name,
                Value = attribute.Value
            });
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: product variant attributes added.");
    }

    /// <summary>
    /// Splits the starting stock of the demo products between their options, the same way an administrator does it:
    /// a correction removes unassigned pieces and another one adds them to the option, so the product total stays the same.
    /// Runs only while no stock movement has an option.
    /// </summary>
    private static async Task SeedProductVariantStockAsync(DatabaseContext context)
    {
        if (await context.StockMovements.AnyAsync(m => m.ProductVariantId != null))
            return;

        (string VariantSku, int Quantity)[] stocks =
        [
            ("IP15PM-256", 10),
            ("IP15PM-512", 8),
            ("K8PRO-BLACK", 20),
            ("K8PRO-WHITE", 15)
        ];

        var variants = await context.ProductVariants
            .Include(v => v.Product)
            .ToListAsync();

        foreach (var stock in stocks)
        {
            // A demo option could have been changed or deleted in an existing database.
            var variant = variants.FirstOrDefault(v => v.Sku == stock.VariantSku);
            if (variant is null)
                continue;

            var total = variant.Product.StockQuantity;
            var assigned = variants.Where(v => v.ProductId == variant.ProductId).Sum(v => v.StockQuantity);
            if (total - assigned < stock.Quantity)
                continue;

            context.StockMovements.Add(new StockMovementEntity
            {
                ProductId = variant.ProductId,
                Type = StockMovementType.Correction,
                Quantity = -stock.Quantity,
                StockAfter = total - stock.Quantity,
                Note = "Raspoređivanje zalihe na opcije"
            });

            context.StockMovements.Add(new StockMovementEntity
            {
                ProductId = variant.ProductId,
                ProductVariantId = variant.Id,
                Type = StockMovementType.Correction,
                Quantity = stock.Quantity,
                StockAfter = total,
                Note = "Raspoređivanje zalihe na opcije"
            });

            variant.StockQuantity = stock.Quantity;
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: product variant stock added.");
    }

    /// <summary>
    /// Demo tags and their links to products. Runs only while there are no tags.
    /// </summary>
    private static async Task SeedTagsAsync(DatabaseContext context)
    {
        if (await context.Tags.AnyAsync())
            return;

        (string TagName, string[] ProductNames)[] tags =
        [
            ("Gaming", ["HP Pavilion Gaming Desktop", "ASUS ROG Zephyrus G14", "AMD Ryzen 9 7950X",
                "NVIDIA GeForce RTX 4080", "NVIDIA GeForce RTX 3070 (polovna)", "Corsair Vengeance DDR5 32GB"]),
            ("RGB", ["ASUS ROG Zephyrus G14", "Keychron K8 Pro Mechanical Keyboard"]),
            ("Wireless", ["Logitech MX Master 3S", "Keychron K8 Pro Mechanical Keyboard"]),
            ("USB-C", ["Logitech MX Master 3S", "Keychron K8 Pro Mechanical Keyboard", "Dell UltraSharp U2723DE"]),
            ("Streaming", ["Blue Yeti USB Microphone", "AMD Ryzen 9 7950X"])
        ];

        var productIds = await context.Products
            .ToDictionaryAsync(p => p.Name, p => p.Id);

        foreach (var (tagName, productNames) in tags)
        {
            var tag = new TagEntity { Name = tagName };
            context.Tags.Add(tag);

            foreach (var productName in productNames)
            {
                // A demo product could have been renamed or deleted in an existing database.
                if (!productIds.TryGetValue(productName, out var productId))
                    continue;

                // The tag has no id yet, so the link uses the navigation; EF fills in TagId when saving.
                context.ProductTags.Add(new ProductTagEntity { ProductId = productId, Tag = tag });
            }
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: tags added.");
    }

    /// <summary>
    /// Demo discounts: one running for a category, one running for a product, one that has ended and one switched off.
    /// Runs only while there are no discounts.
    /// </summary>
    private static async Task SeedDiscountsAsync(DatabaseContext context)
    {
        if (await context.Discounts.AnyAsync())
            return;

        // Dates are relative to the day of seeding, so the demo always has running discounts.
        var today = DateTime.UtcNow.Date;

        // A demo category or product could have been renamed or deleted in an existing database.
        var category = await context.ProductCategories.FirstOrDefaultAsync(x => x.Name == "Periferija");
        if (category is not null)
        {
            context.Discounts.Add(new DiscountEntity
            {
                Name = "Sedmica periferije",
                Percent = 10,
                CategoryId = category.Id,
                StartsAtUtc = today.AddDays(-1),
                EndsAtUtc = today.AddDays(30)
            });
        }

        var product = await context.Products.FirstOrDefaultAsync(x => x.Name == "NVIDIA GeForce RTX 3070 (polovna)");
        if (product is not null)
        {
            context.Discounts.Add(new DiscountEntity
            {
                Name = "Rasprodaja polovnih kartica",
                Percent = 15,
                ProductId = product.Id,
                StartsAtUtc = today.AddDays(-1)
            });
        }

        // Without a product and a category the discount is for the whole shop.
        context.Discounts.Add(new DiscountEntity
        {
            Name = "Black Friday",
            Percent = 20,
            StartsAtUtc = today.AddDays(-30),
            EndsAtUtc = today.AddDays(-27)
        });

        context.Discounts.Add(new DiscountEntity
        {
            Name = "Otkazana akcija",
            Percent = 50,
            StartsAtUtc = today.AddDays(-1),
            IsActive = false
        });

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: discounts added.");
    }

    /// <summary>
    /// One default address for every demo customer. Runs only while there are no addresses.
    /// </summary>
    private static async Task SeedUserAddressesAsync(DatabaseContext context)
    {
        if (await context.UserAddresses.AnyAsync())
            return;

        var customers = await context.Users
            .Where(u => CustomerEmails.Contains(u.Email))
            .ToListAsync();

        foreach (var customer in customers)
        {
            context.UserAddresses.Add(new UserAddressEntity
            {
                MarketUserId = customer.Id,
                Label = "Kuća",
                RecipientName = $"{customer.Firstname} {customer.Lastname}",
                Phone = "061 000 000",
                Street = customer.Address ?? "Titova 1",
                City = customer.City ?? "Sarajevo",
                PostalCode = customer.City switch { "Mostar" => "88000", "Tuzla" => "75000", _ => "71000" },
                Country = "Bosna i Hercegovina",
                IsDefault = true
            });
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: user addresses added.");
    }

    /// <summary>
    /// Kreira demo narudžbe (orders) sa order items.
    /// </summary>
    private static async Task SeedOrdersAsync(DatabaseContext context)
    {
        if (await context.Orders.AnyAsync())
            return;

        // Učitaj demo kupce (ne admin/manager/employee naloge) i proizvode
        var customers = await context.Users
            .Where(u => CustomerEmails.Contains(u.Email))
            .ToListAsync();

        // Narudžbe ispod biraju proizvode po poziciji (Skip/Take), pa redoslijed mora biti stabilan
        var products = await context.Products
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.Id)
            .ToListAsync();

        if (customers.Count < CustomerEmails.Length || products.Count < 12)
        {
            Console.WriteLine("⚠️  Demo customers or products not found. Skipping orders seed.");
            return;
        }

        var orders = new List<OrderEntity>();
        var orderCounter = 1;

        // Order 1 - Completed (customer1, 15 dana prije)
        var customer1 = customers.Single(c => c.Email == CustomerEmails[0]);
        var order1Date = DateTime.UtcNow.AddDays(-15);
        var order1Products = products.Take(3).ToList();

        var order1Items = new List<OrderItemEntity>
        {
            CreateOrderItem(order1Products[0], 1, 0m), // Laptop
            CreateOrderItem(order1Products[1], 1, 10m), // Desktop sa 10% popustom
            CreateOrderItem(order1Products[2], 2, 0m)  // 2x monitor
        };

        var order1 = new OrderEntity
        {
            ReferenceNumber = $"ORD-{orderCounter++:D4}",
            MarketUserId = customer1.Id,
            OrderedAtUtc = order1Date,
            PaidAtUtc = order1Date.AddHours(2),
            Status = OrderStatusType.Completed,
            TotalAmount = order1Items.Sum(i => i.Total),
            Note = "Brza dostava molim.",
            Items = order1Items,
            CreatedAtUtc = order1Date
        };

        orders.Add(order1);

        // Order 2 - Paid (customer2, 10 dana prije)
        var customer2 = customers.Single(c => c.Email == CustomerEmails[1]);
        var order2Date = DateTime.UtcNow.AddDays(-10);
        var order2Products = products.Skip(4).Take(2).ToList(); // Phone + accessories

        var order2Items = new List<OrderItemEntity>
        {
            CreateOrderItem(order2Products[0], 1, 5m), // Phone sa 5% popustom
            CreateOrderItem(order2Products[1], 1, 0m)  // Accessories
        };

        var order2 = new OrderEntity
        {
            ReferenceNumber = $"ORD-{orderCounter++:D4}",
            MarketUserId = customer2.Id,
            OrderedAtUtc = order2Date,
            PaidAtUtc = order2Date.AddMinutes(30),
            Status = OrderStatusType.Paid,
            TotalAmount = order2Items.Sum(i => i.Total),
            Note = null,
            Items = order2Items,
            CreatedAtUtc = order2Date
        };

        orders.Add(order2);

        // Order 3 - Confirmed (customer3, 5 dana prije)
        var customer3 = customers.Single(c => c.Email == CustomerEmails[2]);
        var order3Date = DateTime.UtcNow.AddDays(-5);
        var order3Products = products.Skip(8).Take(4).ToList(); // PC components

        var order3Items = new List<OrderItemEntity>
        {
            CreateOrderItem(order3Products[0], 1, 0m), // CPU
            CreateOrderItem(order3Products[1], 1, 0m), // GPU
            CreateOrderItem(order3Products[2], 2, 15m), // 2x RAM sa 15% popustom
            CreateOrderItem(order3Products[3], 1, 0m)  // SSD
        };

        var order3 = new OrderEntity
        {
            ReferenceNumber = $"ORD-{orderCounter++:D4}",
            MarketUserId = customer3.Id,
            OrderedAtUtc = order3Date,
            PaidAtUtc = null,
            Status = OrderStatusType.Confirmed,
            TotalAmount = order3Items.Sum(i => i.Total),
            Note = "Kontaktirajte me prije dostave.",
            Items = order3Items,
            CreatedAtUtc = order3Date
        };

        orders.Add(order3);

        // Order 4 - Draft (customer1, 2 dana prije)
        var order4Date = DateTime.UtcNow.AddDays(-2);
        var order4Products = products.Skip(6).Take(2).ToList();

        var order4Items = new List<OrderItemEntity>
        {
            CreateOrderItem(order4Products[0], 1, 0m),
            CreateOrderItem(order4Products[1], 3, 20m) // 3x keyboards sa 20% popustom
        };

        var order4 = new OrderEntity
        {
            ReferenceNumber = $"ORD-{orderCounter++:D4}",
            MarketUserId = customer1.Id,
            OrderedAtUtc = order4Date,
            PaidAtUtc = null,
            Status = OrderStatusType.Draft,
            TotalAmount = order4Items.Sum(i => i.Total),
            Note = "Još razmišljam o boji...",
            Items = order4Items,
            CreatedAtUtc = order4Date
        };

        orders.Add(order4);

        // Order 5 - Cancelled (customer2, 7 dana prije)
        var order5Date = DateTime.UtcNow.AddDays(-7);
        var order5Products = products.Skip(3).Take(1).ToList();

        var order5Items = new List<OrderItemEntity>
        {
            CreateOrderItem(order5Products[0], 1, 0m)
        };

        var order5 = new OrderEntity
        {
            ReferenceNumber = $"ORD-{orderCounter++:D4}",
            MarketUserId = customer2.Id,
            OrderedAtUtc = order5Date,
            PaidAtUtc = null,
            Status = OrderStatusType.Cancelled,
            TotalAmount = order5Items.Sum(i => i.Total),
            Note = "Otkazan na zahtjev korisnika.",
            Items = order5Items,
            CreatedAtUtc = order5Date
        };

        orders.Add(order5);

        // Order 6 - Recent Paid (customer3, 1 dan prije)
        var order6Date = DateTime.UtcNow.AddDays(-1);
        var order6Products = products.Skip(10).Take(2).ToList();

        var order6Items = new List<OrderItemEntity>
        {
            CreateOrderItem(order6Products[0], 2, 0m),
            CreateOrderItem(order6Products[1], 1, 5m)
        };

        var order6 = new OrderEntity
        {
            ReferenceNumber = $"ORD-{orderCounter++:D4}",
            MarketUserId = customer3.Id,
            OrderedAtUtc = order6Date,
            PaidAtUtc = order6Date.AddHours(1),
            Status = OrderStatusType.Paid,
            TotalAmount = order6Items.Sum(i => i.Total),
            Note = "Express dostava.",
            Items = order6Items,
            CreatedAtUtc = order6Date
        };

        orders.Add(order6);

        var addresses = await context.UserAddresses
            .Where(x => x.IsDefault)
            .ToListAsync();

        var courierPrice = await context.ShopSettings.Select(x => x.CourierPrice).SingleAsync();

        foreach (var order in orders)
        {
            var address = addresses.FirstOrDefault(x => x.MarketUserId == order.MarketUserId);

            // ORD-0002 and ORD-0004 are picked up in the store, the others are delivered by a courier.
            if (address is null || order.ReferenceNumber is "ORD-0002" or "ORD-0004")
            {
                order.DeliveryMethod = DeliveryMethodType.StorePickup;
            }
            else
            {
                order.DeliveryMethod = DeliveryMethodType.Courier;
                order.DeliveryRecipientName = address.RecipientName;
                order.DeliveryPhone = address.Phone;
                order.DeliveryStreet = address.Street;
                order.DeliveryCity = address.City;
                order.DeliveryPostalCode = address.PostalCode;
                order.DeliveryCountry = address.Country;
                order.DeliveryPrice = courierPrice;
                order.TotalAmount += order.DeliveryPrice;
            }

            AddStatusHistory(context, order);
        }

        context.Orders.AddRange(orders);
        await context.SaveChangesAsync();

        Console.WriteLine($"✅ Dynamic seed: {orders.Count} orders added with {orders.Sum(o => o.Items.Count)} total items.");
    }

    /// <summary>
    /// Demo customer with a completed order, for trying out the reviews.
    /// Checked by email (not "are there any users"), so the account is also added to an existing database.
    /// </summary>
    private static async Task SeedDemoBuyerAsync(DatabaseContext context)
    {
        if (await context.Users.AnyAsync(x => x.Email == DemoBuyerEmail))
            return;

        var hasher = new PasswordHasher<MarketUserEntity>();

        var buyer = new MarketUserEntity
        {
            Firstname = "Edin",
            Lastname = "Alibegović",
            Email = DemoBuyerEmail,
            PasswordHash = hasher.HashPassword(null!, "Edin123!"),
            IsAdmin = false,
            IsManager = false,
            IsEmployee = false,
            IsEnabled = true
        };

        context.Users.Add(buyer);

        string[] productNames = ["Dell XPS 15 9530", "Logitech MX Master 3S", "Keychron K8 Pro Mechanical Keyboard"];
        var products = await context.Products
            .Where(x => productNames.Contains(x.Name))
            .ToListAsync();

        // The demo products could have been renamed or deleted in an existing database.
        if (products.Count > 0)
        {
            var orderedAt = DateTime.UtcNow.AddDays(-12);
            var items = products.Select(x => CreateOrderItem(x, 1, 0m)).ToList();

            var order = new OrderEntity
            {
                ReferenceNumber = "ORD-0007",
                MarketUserId = 0, // EF sets the id from MarketUser when the new user is saved
                MarketUser = buyer,
                OrderedAtUtc = orderedAt,
                PaidAtUtc = orderedAt.AddHours(1),
                Status = OrderStatusType.Completed,
                TotalAmount = items.Sum(x => x.Total),
                DeliveryMethod = DeliveryMethodType.StorePickup,
                Items = items
            };

            context.Orders.Add(order);
            AddStatusHistory(context, order);
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: demo buyer added.");
    }

    /// <summary>
    /// Payments of the demo orders (ORD-0001 to ORD-0007). Runs only while there are no payments, so an existing
    /// database gets them too. Other old orders stay without a payment.
    /// </summary>
    private static async Task SeedPaymentsAsync(DatabaseContext context)
    {
        if (await context.Payments.AnyAsync())
            return;

        string[] referenceNumbers = ["ORD-0001", "ORD-0002", "ORD-0003", "ORD-0004", "ORD-0005", "ORD-0006", "ORD-0007"];
        var orders = await context.Orders
            .Where(x => referenceNumbers.Contains(x.ReferenceNumber))
            .ToListAsync();

        var currencyIds = await context.Currencies.ToDictionaryAsync(x => x.Code, x => x.Id);

        foreach (var order in orders)
        {
            // ORD-0004 (draft) and ORD-0005 (cancelled) are cash, ORD-0003 and ORD-0006 are cards in EUR.
            bool isCash = order.PaidAtUtc is null && order.ReferenceNumber is ("ORD-0004" or "ORD-0005");
            bool isEur = order.ReferenceNumber is "ORD-0003" or "ORD-0006";
            decimal rate = isEur ? ExchangeRateEntity.EurRateToBam : 1m;

            context.Payments.Add(new PaymentEntity
            {
                OrderId = order.Id,
                Method = isCash ? PaymentMethodType.CashOnDelivery : PaymentMethodType.Card,
                Status = order.PaidAtUtc is not null ? PaymentStatusType.Paid
                    : order.Status == OrderStatusType.Cancelled ? PaymentStatusType.Cancelled
                    : PaymentStatusType.Pending,
                CurrencyId = currencyIds[isEur ? PaymentEntity.Constraints.EurCurrencyCode : PaymentEntity.Constraints.BaseCurrencyCode],
                Amount = Math.Round(order.TotalAmount / rate, 2, MidpointRounding.AwayFromZero),
                ExchangeRate = rate
            });
        }

        await context.SaveChangesAsync();

        Console.WriteLine($"✅ Dynamic seed: {orders.Count} demo payments added.");
    }

    /// <summary>
    /// Three demo buyback requests in different statuses, without photos. Runs only while there are no requests.
    /// </summary>
    private static async Task SeedBuybackAsync(DatabaseContext context)
    {
        if (await context.BuybackRequests.AnyAsync())
            return;

        var nina = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[0]);
        var iris = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[1]);
        var azra = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[2]);
        var employee = await context.Users.FirstOrDefaultAsync(x => x.Email == "employee@market.local");
        var category = await context.ProductCategories.OrderBy(x => x.Id).FirstOrDefaultAsync(x => x.Name == "Periferija");

        // The demo data could have been changed in an existing database.
        if (nina is null || iris is null || azra is null || employee is null || category is null)
            return;

        var now = DateTime.UtcNow;

        // 1. Waits for a review
        var submitted = new BuybackRequestEntity
        {
            ReferenceNumber = "BUY-0001", MarketUserId = nina.Id, ProductCategoryId = category.Id,
            DeviceName = "Logitech G Pro X", Brand = "Logitech", Description = "Slušalice korištene godinu dana, sve radi. Uz njih ide kutija.",
            CustomerConditionGrade = 4, ExpectedPrice = 120m, Status = BuybackStatus.Submitted
        };

        // 2. The customer brings the item on the next working day after tomorrow at 9:00 UTC
        var appointmentAt = now.Date.AddDays(2).AddHours(9);
        while (appointmentAt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            appointmentAt = appointmentAt.AddDays(1);

        var scheduled = new BuybackRequestEntity
        {
            ReferenceNumber = "BUY-0002", MarketUserId = iris.Id, ProductCategoryId = category.Id,
            DeviceName = "PlayStation 5 DualSense", Brand = "Sony", Description = "Kontroler s manjom ogrebotinom, baterija dobra.",
            CustomerConditionGrade = 3, ExpectedPrice = 70m, EstimatedPrice = 60m, Status = BuybackStatus.AppointmentScheduled,
            Appointment = new AppointmentEntity { StartsAtUtc = appointmentAt, Status = AppointmentStatus.Scheduled }
        };

        // 3. Sold to the shop, not yet in the catalog
        var completed = new BuybackRequestEntity
        {
            ReferenceNumber = "BUY-0003", MarketUserId = azra.Id, ProductCategoryId = category.Id,
            DeviceName = "Razer BlackWidow V3", Brand = "Razer", Description = "Mehanička tastatura, jedna tipka se teže pritišće.",
            CustomerConditionGrade = 4, EstimatedPrice = 90m, Status = BuybackStatus.Completed,
            Appointment = new AppointmentEntity { StartsAtUtc = now.Date.AddDays(-1).AddHours(9), Status = AppointmentStatus.Completed },
            Appraisal = new BuybackAppraisalEntity
            {
                AppraisedByUserId = employee.Id, ConditionGrade = 3, FinalPrice = 80m,
                PayoutMethod = PayoutMethod.Cash, Note = "Tipka Enter zapinje, ostalo je ispravno."
            }
        };

        context.BuybackRequests.AddRange(submitted, scheduled, completed);

        context.BuybackStatusHistories.AddRange(
            new BuybackStatusHistoryEntity { BuybackRequest = submitted, Status = BuybackStatus.Submitted, ChangedAtUtc = now.AddHours(-3), ChangedByUserId = nina.Id },

            new BuybackStatusHistoryEntity { BuybackRequest = scheduled, Status = BuybackStatus.Submitted, ChangedAtUtc = now.AddDays(-2), ChangedByUserId = iris.Id },
            new BuybackStatusHistoryEntity { BuybackRequest = scheduled, Status = BuybackStatus.PreApproved, ChangedAtUtc = now.AddDays(-1), ChangedByUserId = employee.Id },
            new BuybackStatusHistoryEntity { BuybackRequest = scheduled, Status = BuybackStatus.AppointmentScheduled, ChangedAtUtc = now.AddHours(-5), ChangedByUserId = iris.Id },

            new BuybackStatusHistoryEntity { BuybackRequest = completed, Status = BuybackStatus.Submitted, ChangedAtUtc = now.AddDays(-6), ChangedByUserId = azra.Id },
            new BuybackStatusHistoryEntity { BuybackRequest = completed, Status = BuybackStatus.PreApproved, ChangedAtUtc = now.AddDays(-5), ChangedByUserId = employee.Id },
            new BuybackStatusHistoryEntity { BuybackRequest = completed, Status = BuybackStatus.AppointmentScheduled, ChangedAtUtc = now.AddDays(-4), ChangedByUserId = azra.Id },
            new BuybackStatusHistoryEntity { BuybackRequest = completed, Status = BuybackStatus.Completed, ChangedAtUtc = now.Date.AddDays(-1).AddHours(9).AddMinutes(20), ChangedByUserId = employee.Id });

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: buyback requests added.");
    }

    /// <summary>
    /// Three demo B2B quotes in different statuses. Runs only while there are no quotes.
    /// </summary>
    private static async Task SeedB2BQuotesAsync(DatabaseContext context)
    {
        if (await context.B2BQuotes.AnyAsync())
            return;

        var nina = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[0]);
        var iris = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[1]);
        var azra = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[2]);
        var employee = await context.Users.FirstOrDefaultAsync(x => x.Email == "employee@market.local");
        var mouse = await context.Products.FirstOrDefaultAsync(x => x.Name == "Logitech MX Master 3S");
        var monitor = await context.Products.FirstOrDefaultAsync(x => x.Name == "Dell UltraSharp U2723DE");
        var memory = await context.Products.FirstOrDefaultAsync(x => x.Name == "Corsair Vengeance DDR5 32GB");
        var graphicsCard = await context.Products.FirstOrDefaultAsync(x => x.Name == "NVIDIA GeForce RTX 4080");

        // The demo data could have been changed in an existing database.
        if (nina is null || iris is null || azra is null || employee is null
            || mouse is null || monitor is null || memory is null || graphicsCard is null)
            return;

        var now = DateTime.UtcNow;

        // 1. Waits for an offer
        var submitted = new B2BQuoteEntity
        {
            ReferenceNumber = "B2B-0001", MarketUserId = nina.Id, CompanyName = "Gimnazija Demo", CompanyIdNumber = "4200000000001",
            ContactName = "Nina Bijedić", ContactPhone = "061 111 222", Note = "Oprema za novi kabinet informatike.",
            Status = B2BQuoteStatus.Submitted, TotalAmount = (20 * mouse.Price + 5 * monitor.Price) * 0.90m
        };

        // 2. The company asked for 50 pieces, the shop offers 40 with a bigger discount
        var offered = new B2BQuoteEntity
        {
            ReferenceNumber = "B2B-0002", MarketUserId = iris.Id, CompanyName = "Demo Igraonica d.o.o.", CompanyIdNumber = "4200000000002",
            ContactName = "Iris Memić", ContactPhone = "061 333 444",
            Status = B2BQuoteStatus.Offered, TotalAmount = 40 * memory.Price * 0.88m, ValidUntilUtc = now.AddDays(14)
        };

        // 3. The shop cannot get that many pieces
        var rejected = new B2BQuoteEntity
        {
            ReferenceNumber = "B2B-0003", MarketUserId = azra.Id, CompanyName = "Demo Esport Klub", CompanyIdNumber = "4200000000003",
            ContactName = "Azra Smajić", ContactPhone = "061 555 666", Note = "Potrebno do kraja mjeseca.",
            Status = B2BQuoteStatus.Rejected, TotalAmount = 60 * graphicsCard.Price * 0.90m
        };

        context.B2BQuotes.AddRange(submitted, offered, rejected);

        context.B2BQuoteItems.AddRange(
            new B2BQuoteItemEntity { B2BQuote = submitted, ProductId = mouse.Id, RequestedQuantity = 20, UnitPrice = mouse.Price, DiscountPercent = 0.10m },
            new B2BQuoteItemEntity { B2BQuote = submitted, ProductId = monitor.Id, RequestedQuantity = 5, UnitPrice = monitor.Price, DiscountPercent = 0.10m },
            new B2BQuoteItemEntity { B2BQuote = offered, ProductId = memory.Id, RequestedQuantity = 50, OfferedQuantity = 40, UnitPrice = memory.Price, DiscountPercent = 0.12m },
            new B2BQuoteItemEntity { B2BQuote = rejected, ProductId = graphicsCard.Id, RequestedQuantity = 60, UnitPrice = graphicsCard.Price, DiscountPercent = 0.10m });

        context.B2BQuoteStatusHistories.AddRange(
            new B2BQuoteStatusHistoryEntity { B2BQuote = submitted, Status = B2BQuoteStatus.Submitted, ChangedAtUtc = now.AddHours(-2), ChangedByUserId = nina.Id },

            new B2BQuoteStatusHistoryEntity { B2BQuote = offered, Status = B2BQuoteStatus.Submitted, ChangedAtUtc = now.AddDays(-2), ChangedByUserId = iris.Id },
            new B2BQuoteStatusHistoryEntity { B2BQuote = offered, Status = B2BQuoteStatus.Offered, ChangedAtUtc = now.AddDays(-1), ChangedByUserId = employee.Id, Note = "Možemo ponuditi 40 komada, zato smo povećali popust." },

            new B2BQuoteStatusHistoryEntity { B2BQuote = rejected, Status = B2BQuoteStatus.Submitted, ChangedAtUtc = now.AddDays(-4), ChangedByUserId = azra.Id },
            new B2BQuoteStatusHistoryEntity { B2BQuote = rejected, Status = B2BQuoteStatus.Rejected, ChangedAtUtc = now.AddDays(-3), ChangedByUserId = employee.Id, Note = "Traženu količinu ne možemo nabaviti u tom roku." });

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: B2B quotes added.");
    }

    /// <summary>
    /// Demo reviews, only for products from completed orders (the same rule as in the API).
    /// The demo buyer reviews one product; the others stay free for trying out "write a review".
    /// Runs only while there are no reviews.
    /// </summary>
    private static async Task SeedReviewsAsync(DatabaseContext context)
    {
        if (await context.Reviews.AnyAsync())
            return;

        var purchases = await context.OrderItems
            .Where(x => x.Order!.Status == OrderStatusType.Completed)
            .Select(x => new { x.ProductId, ProductName = x.Product!.Name, x.Order!.MarketUserId, x.Order.MarketUser!.Email })
            .Distinct() // the same product can be in more orders of one customer, but the review is only one
            .ToListAsync();

        foreach (var purchase in purchases)
        {
            if (purchase.Email == CustomerEmails[0] && purchase.ProductName == "Lenovo ThinkPad X1 Carbon Gen 11")
                context.Reviews.Add(new ReviewEntity { ProductId = purchase.ProductId, MarketUserId = purchase.MarketUserId, Rating = 5, Comment = "Lagan, tih i baterija traje cijeli dan." });

            if (purchase.Email == CustomerEmails[0] && purchase.ProductName == "Dell XPS 15 9530")
                context.Reviews.Add(new ReviewEntity { ProductId = purchase.ProductId, MarketUserId = purchase.MarketUserId, Rating = 4, Comment = "Odličan ekran, ali se pod opterećenjem grije." });

            // A rating without a comment is allowed.
            if (purchase.Email == CustomerEmails[0] && purchase.ProductName == "HP Pavilion Gaming Desktop")
                context.Reviews.Add(new ReviewEntity { ProductId = purchase.ProductId, MarketUserId = purchase.MarketUserId, Rating = 3 });

            if (purchase.Email == DemoBuyerEmail && purchase.ProductName == "Dell XPS 15 9530")
                context.Reviews.Add(new ReviewEntity { ProductId = purchase.ProductId, MarketUserId = purchase.MarketUserId, Rating = 5, Comment = "Brz i za programiranje i za igre." });
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: reviews added.");
    }

    /// <summary>
    /// Demo likes and dislikes from two customers. The demo buyer has none, so they can be tried out.
    /// Runs only while there are no reactions.
    /// </summary>
    private static async Task SeedReviewReactionsAsync(DatabaseContext context)
    {
        if (await context.ReviewReactions.AnyAsync())
            return;

        var iris = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[1]);
        var azra = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[2]);
        var reviews = await context.Reviews.ToListAsync();

        foreach (var review in reviews)
        {
            // The same rule as in the API: nobody reacts to their own review.
            if (iris is not null && review.MarketUserId != iris.Id)
                context.ReviewReactions.Add(new ReviewReactionEntity { ReviewId = review.Id, MarketUserId = iris.Id, IsLike = true });

            // Azra likes only the reviews with 5 stars and dislikes the others.
            if (azra is not null && review.MarketUserId != azra.Id)
                context.ReviewReactions.Add(new ReviewReactionEntity { ReviewId = review.Id, MarketUserId = azra.Id, IsLike = review.Rating == 5 });
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: review reactions added.");
    }

    /// <summary>
    /// Demo favorites of the demo buyer. Runs only while there are no favorites.
    /// </summary>
    private static async Task SeedFavoritesAsync(DatabaseContext context)
    {
        if (await context.UserProductFavorites.AnyAsync())
            return;

        var buyer = await context.Users.FirstOrDefaultAsync(x => x.Email == DemoBuyerEmail);
        if (buyer is null)
            return;

        string[] productNames = ["ASUS ROG Zephyrus G14", "Logitech MX Master 3S", "NVIDIA GeForce RTX 4080"];
        var products = await context.Products
            .Where(x => productNames.Contains(x.Name))
            .OrderBy(x => x.Id)
            .ToListAsync();

        // A different day for each product, so the order "newest first" is visible.
        for (var i = 0; i < products.Count; i++)
        {
            context.UserProductFavorites.Add(new UserProductFavoriteEntity
            {
                UserId = buyer.Id,
                ProductId = products[i].Id,
                FavoritedAt = DateTime.UtcNow.AddDays(i - products.Count)
            });
        }

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: favorites added.");
    }

    /// <summary>
    /// Demo cart of the customer Nina: a product, an option and an item saved for later. Runs only while there are no carts.
    /// </summary>
    private static async Task SeedCartAsync(DatabaseContext context)
    {
        if (await context.Carts.AnyAsync())
            return;

        var nina = await context.Users.FirstOrDefaultAsync(x => x.Email == CustomerEmails[0]);
        var mouse = await context.Products.FirstOrDefaultAsync(x => x.Name == "Logitech MX Master 3S");
        var monitor = await context.Products.FirstOrDefaultAsync(x => x.Name == "Dell UltraSharp U2723DE");
        var keyboard = await context.ProductVariants.FirstOrDefaultAsync(x => x.Sku == "K8PRO-BLACK");

        // The demo data could have been changed in an existing database.
        if (nina is null || mouse is null || monitor is null || keyboard is null)
            return;

        var cart = new CartEntity { MarketUserId = nina.Id };

        context.CartItems.AddRange(
            new CartItemEntity { Cart = cart, ProductId = mouse.Id, Quantity = 2 },
            new CartItemEntity { Cart = cart, ProductId = keyboard.ProductId, ProductVariantId = keyboard.Id, Quantity = 1 },
            new CartItemEntity { Cart = cart, ProductId = monitor.Id, Quantity = 1, IsSavedForLater = true });

        await context.SaveChangesAsync();

        Console.WriteLine("✅ Dynamic seed: demo cart added.");
    }

    /// <summary>
    /// Kreira demo promocije (baneri na početnoj stranici) ako ih još nema u bazi.
    /// </summary>
    private static async Task SeedPromotionsAsync(DatabaseContext context)
    {
        if (await context.Promotions.AnyAsync())
            return;

        var promotions = new List<PromotionEntity>
        {
            new PromotionEntity
            {
                Title = "Zimska rasprodaja - Do 50% popusta!",
                ImageUrl = "https://images.unsplash.com/photo-1491002052546-bf38f186af56?w=800&h=300&fit=crop",
                TargetUrl = "/products?category=zimska-oprema",
                SortOrder = 1,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-30)
            },
            new PromotionEntity
            {
                Title = "Novi proizvodi - Pogledajte kolekciju",
                ImageUrl = "https://images.unsplash.com/photo-1607082348824-0a96f2a4b9da?w=800&h=300&fit=crop",
                TargetUrl = "/products?sort=newest",
                SortOrder = 2,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-25)
            },
            new PromotionEntity
            {
                Title = "Besplatna dostava za narudžbe preko 50 BAM",
                ImageUrl = "https://images.unsplash.com/photo-1566576721346-d4a3b4eaeb55?w=800&h=300&fit=crop",
                TargetUrl = null,
                SortOrder = 3,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-20)
            },
            new PromotionEntity
            {
                Title = "Akcija - Brendirana oprema -30%",
                ImageUrl = "https://images.unsplash.com/photo-1441986300917-64674bd600d8?w=800&h=300&fit=crop",
                TargetUrl = "/products?brand=premium",
                SortOrder = 4,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-15)
            },
            new PromotionEntity
            {
                Title = "Loyalty program - Sakupljajte bodove",
                ImageUrl = "https://images.unsplash.com/photo-1556742393-d75f468bfcb0?w=800&h=300&fit=crop",
                TargetUrl = "/loyalty",
                SortOrder = 5,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-10)
            }
        };

        context.Promotions.AddRange(promotions);
        await context.SaveChangesAsync();

        Console.WriteLine($"✅ Dynamic seed: {promotions.Count} promotions added.");
    }

    /// <summary>
    /// Približni kursevi za USD, CHF, GBP i RSD na četiri datuma u 2026, da konverzija radi odmah nakon pokretanja.
    /// Valute i fiksni kurs EUR (1,95583) dolaze iz migracije (StaticDataSeeder).
    /// Nisu stvarni kursevi: u produkciji ih unosi administrator ili se preuzimaju preko ExchangeRates:Provider.
    /// </summary>
    private static async Task SeedExchangeRatesAsync(DatabaseContext context)
    {
        const string source = "Seed (približno)";

        if (await context.ExchangeRates.AnyAsync(r => r.Source == source))
            return;

        // KM za 1 jedinicu valute, redom za 01.01, 01.04, 01.07. i 01.10.2026.
        var approximateRates = new Dictionary<string, decimal[]>
        {
            ["USD"] = [1.6650m, 1.6800m, 1.6600m, 1.6750m],
            ["CHF"] = [2.0900m, 2.1000m, 2.0850m, 2.0950m],
            ["GBP"] = [2.2400m, 2.2550m, 2.2300m, 2.2450m],
            ["RSD"] = [0.016690m, 0.016685m, 0.016692m, 0.016688m]
        };

        DateTime[] validFromDates =
        [
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc)
        ];

        var codes = approximateRates.Keys.ToList();
        var currencyIdsByCode = await context.Currencies
            .Where(c => codes.Contains(c.Code))
            .ToDictionaryAsync(c => c.Code, c => c.Id);

        var rates = new List<ExchangeRateEntity>();
        foreach (var (code, values) in approximateRates)
        {
            if (!currencyIdsByCode.TryGetValue(code, out var currencyId))
                continue;

            for (var i = 0; i < validFromDates.Length; i++)
            {
                rates.Add(new ExchangeRateEntity
                {
                    CurrencyId = currencyId,
                    RateToBase = values[i],
                    ValidFromUtc = validFromDates[i],
                    Source = source,
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
        }

        context.ExchangeRates.AddRange(rates);
        await context.SaveChangesAsync();

        Console.WriteLine($"✅ Dynamic seed: {rates.Count} approximate exchange rates added.");
    }

    /// <summary>
    /// About 120 finished orders from the last 18 months, so the dashboard has something to show.
    /// Checked by reference number (not "are there any orders"), so an existing database gets them too, but only once.
    /// </summary>
    private static async Task SeedDemoSalesAsync(DatabaseContext context)
    {
        if (await context.Orders.AnyAsync(x => x.ReferenceNumber.StartsWith("DEMO-")))
            return;

        // Products with options are left out, because an order item would need the chosen option.
        var products = await context.Products
            .Where(x => x.IsEnabled && x.Condition == ProductCondition.New && !x.Variants.Any())
            .OrderBy(x => x.Id)
            .ToListAsync();

        var cheapProducts = products.Where(x => x.Price < 500m).ToList();
        var expensiveProducts = products.Where(x => x.Price >= 500m).ToList();

        // The demo products could have been changed or deleted in an existing database.
        if (cheapProducts.Count == 0 || expensiveProducts.Count == 0)
        {
            Console.WriteLine("⚠️  Products for the demo sales not found. Skipping demo sales seed.");
            return;
        }

        #region Customers

        // New accounts, so the orders of the other demo customers stay as they are.
        var hasher = new PasswordHasher<MarketUserEntity>();

        List<MarketUserEntity> customers =
        [
            new() { Firstname = "Haris", Lastname = "Kovačević", Email = "haris@market.local", PasswordHash = "", Address = "Ferhadija 12" },
            new() { Firstname = "Lejla", Lastname = "Hadžić", Email = "lejla@market.local", PasswordHash = "", Address = "Zmaja od Bosne 8" },
            new() { Firstname = "Tarik", Lastname = "Begić", Email = "tarik@market.local", PasswordHash = "", Address = "Grbavička 45" },
            new() { Firstname = "Amina", Lastname = "Delić", Email = "amina@market.local", PasswordHash = "", Address = "Alipašina 30" },
            new() { Firstname = "Marko", Lastname = "Jurić", Email = "marko@market.local", PasswordHash = "", Address = "Kolodvorska 5" }
        ];

        foreach (var customer in customers)
        {
            customer.PasswordHash = hasher.HashPassword(null!, "Customer123!");
            customer.City = "Sarajevo";
            customer.IsEnabled = true;
        }

        context.Users.AddRange(customers);

        #endregion

        #region Days

        // One order a day in the last 60 days, and before that one every 8 days.
        var daysAgo = new List<int>();

        for (int day = 1; day <= 60; day++)
            daysAgo.Add(day);

        for (int day = 68; day <= 540; day += 8)
            daysAgo.Add(day);

        #endregion

        var courierPrice = await context.ShopSettings.Select(x => x.CourierPrice).SingleAsync();
        var currencyIds = await context.Currencies.ToDictionaryAsync(x => x.Code, x => x.Id);

        // The same starting number gives the same "random" orders every time.
        var random = new Random(98);

        for (int i = 0; i < daysAgo.Count; i++)
        {
            #region Items

            var items = new List<OrderItemEntity>();
            int itemCount = random.Next(1, 4); // 1 to 3

            for (int j = 0; j < itemCount; j++)
            {
                // Cheap products are sold more often and in bigger quantities.
                bool isCheap = random.Next(10) < 7;
                var product = isCheap
                    ? cheapProducts[random.Next(cheapProducts.Count)]
                    : expensiveProducts[random.Next(expensiveProducts.Count)];
                int quantity = isCheap ? random.Next(1, 4) : 1;

                // The same product cannot be in the order twice.
                if (items.All(x => x.ProductId != product.Id))
                    items.Add(CreateOrderItem(product, quantity, 0m));
            }

            #endregion

            #region Order

            // Every 12th order is cancelled before the payment.
            bool isCancelled = i % 12 == 5;

            // The newest orders are picked up in the store, because a courier needs up to 3 days.
            bool isPickup = daysAgo[i] <= 4 || random.Next(3) == 0;

            int paymentKind = random.Next(10);
            bool isCash = paymentKind < 3;
            bool isEur = paymentKind is 3 or 4;

            var customer = customers[random.Next(customers.Count)];
            var orderedAt = DateTime.UtcNow.Date.AddDays(-daysAgo[i]).AddHours(random.Next(7, 19)).AddMinutes(random.Next(60));
            var confirmedAt = orderedAt.AddMinutes(random.Next(5, 60));
            var completedAt = isPickup ? orderedAt.AddHours(random.Next(2, 5)) : orderedAt.AddHours(random.Next(48, 73));

            // A card is paid right after the order is confirmed, cash when the customer gets the products.
            var paidAt = isCash ? completedAt : confirmedAt.AddMinutes(random.Next(5, 60));

            var deliveryPrice = isPickup ? 0m : courierPrice;

            var order = new OrderEntity
            {
                ReferenceNumber = $"DEMO-{i + 1:D4}",
                MarketUserId = 0, // EF sets the id from MarketUser when the new user is saved
                MarketUser = customer,
                OrderedAtUtc = orderedAt,
                PaidAtUtc = isCancelled ? null : paidAt,
                Status = isCancelled ? OrderStatusType.Cancelled : OrderStatusType.Completed,
                DeliveryMethod = isPickup ? DeliveryMethodType.StorePickup : DeliveryMethodType.Courier,
                DeliveryPrice = deliveryPrice,
                TotalAmount = items.Sum(x => x.Total) + deliveryPrice,
                Items = items
            };

            if (!isPickup)
            {
                order.DeliveryRecipientName = $"{customer.Firstname} {customer.Lastname}";
                order.DeliveryPhone = "061 000 000";
                order.DeliveryStreet = customer.Address;
                order.DeliveryCity = customer.City;
                order.DeliveryPostalCode = "71000";
                order.DeliveryCountry = "Bosna i Hercegovina";
            }

            context.Orders.Add(order);

            #endregion

            #region Payment

            // Without Stripe ids: the money was never at Stripe, so these orders cannot be refunded.
            decimal rate = isEur ? ExchangeRateEntity.EurRateToBam : 1m;

            context.Payments.Add(new PaymentEntity
            {
                Order = order,
                Method = isCash ? PaymentMethodType.CashOnDelivery : PaymentMethodType.Card,
                Status = isCancelled ? PaymentStatusType.Cancelled : PaymentStatusType.Paid,
                CurrencyId = currencyIds[isEur ? PaymentEntity.Constraints.EurCurrencyCode : PaymentEntity.Constraints.BaseCurrencyCode],
                Amount = Math.Round(order.TotalAmount / rate, 2, MidpointRounding.AwayFromZero),
                ExchangeRate = rate
            });

            #endregion

            #region Status history

            context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
            {
                Order = order, Status = OrderStatusType.Draft, ChangedAtUtc = orderedAt
            });

            if (isCancelled)
            {
                context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
                {
                    Order = order, Status = OrderStatusType.Cancelled, ChangedAtUtc = confirmedAt, Note = "Kupac je odustao od kupovine."
                });
                continue;
            }

            context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
            {
                Order = order, Status = OrderStatusType.Confirmed, ChangedAtUtc = confirmedAt
            });

            if (!isCash)
            {
                context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
                {
                    Order = order, Status = OrderStatusType.Paid, ChangedAtUtc = paidAt, Note = "Plaćeno karticom."
                });
            }

            if (!isPickup)
            {
                context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
                {
                    Order = order, Status = OrderStatusType.Shipped, ChangedAtUtc = orderedAt.AddDays(1), Note = "Paket je predan kuriru."
                });
            }

            context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
            {
                Order = order, Status = OrderStatusType.Completed, ChangedAtUtc = completedAt
            });

            #endregion
        }

        await context.SaveChangesAsync();

        Console.WriteLine($"✅ Dynamic seed: {daysAgo.Count} demo sales added.");
    }

    /// <summary>
    /// Adds the statuses a demo order had before its current one. The stock is not changed by demo orders.
    /// </summary>
    private static void AddStatusHistory(DatabaseContext context, OrderEntity order)
    {
        context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            Order = order, Status = OrderStatusType.Draft, ChangedAtUtc = order.OrderedAtUtc
        });

        if (order.Status == OrderStatusType.Cancelled)
        {
            context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
            {
                Order = order, Status = OrderStatusType.Cancelled, ChangedAtUtc = order.OrderedAtUtc.AddHours(5), Note = "Kupac je odustao od kupovine."
            });
        }
        else if (order.Status != OrderStatusType.Draft)
        {
            context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
            {
                Order = order, Status = OrderStatusType.Confirmed, ChangedAtUtc = order.OrderedAtUtc.AddMinutes(10)
            });
        }

        if (order.PaidAtUtc is not null)
        {
            context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
            {
                Order = order, Status = OrderStatusType.Paid, ChangedAtUtc = order.PaidAtUtc.Value
            });
        }

        if (order.Status == OrderStatusType.Completed)
        {
            if (order.DeliveryMethod == DeliveryMethodType.Courier)
            {
                context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
                {
                    Order = order, Status = OrderStatusType.Shipped, ChangedAtUtc = order.OrderedAtUtc.AddDays(1), Note = "Paket je predan kuriru."
                });
            }

            context.OrderStatusHistories.Add(new OrderStatusHistoryEntity
            {
                Order = order, Status = OrderStatusType.Completed, ChangedAtUtc = order.OrderedAtUtc.AddDays(3)
            });
        }
    }

    /// <summary>
    /// Helper metoda za kreiranje order itema sa kalkulacijama.
    /// </summary>
    private static OrderItemEntity CreateOrderItem(
        ProductEntity product,
        decimal quantity,
        decimal discountPercent)
    {
        var unitPrice = product.Price;
        var subtotal = quantity * unitPrice;
        var discountAmount = discountPercent > 0
            ? Math.Round(subtotal * (discountPercent / 100), 2)
            : 0m;
        var total = subtotal - discountAmount;

        return new OrderItemEntity
        {
            ProductId = product.Id,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Subtotal = subtotal,
            DiscountPercent = discountPercent > 0 ? discountPercent / 100 : null, // fraction, like in orders from the API
            DiscountAmount = discountAmount > 0 ? discountAmount : null,
            Total = total,
            Order = null, // EF sets the relationship when the item is added to OrderEntity.Items
            CreatedAtUtc = DateTime.UtcNow
        };
    }
}