// Data/InventoryDbContext.cs
using InventoryAPI.Models;
using InventoryAPI.Models.Auth;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Data
{
    public class InventoryDbContext : DbContext
    {
        public InventoryDbContext(DbContextOptions<InventoryDbContext> options)
            : base(options)
        {
        }

        // ====== نظام المصادقة والتفويض ======
        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; } 
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<UserSession> UserSessions { get; set; }
        public DbSet<UserActivity> UserActivities { get; set; }
        public DbSet<PasswordResetCode> PasswordResetCodes { get; set; }

        // ====== الأساسيات ======
        public DbSet<Product> Products { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<SubCategory> SubCategories { get; set; }
        public DbSet<Warehouse> Warehouses { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<Customer> Customers { get; set; }

        // ====== منتجات موقع المصنع (مستقلة عن مخزون النظام الحالي) ======
        public DbSet<WebsiteProduct> WebsiteProducts { get; set; }
        public DbSet<WebsiteProductImage> WebsiteProductImages { get; set; }

        // ====== الحسابات والتكاليف ======
        public DbSet<Account> Accounts { get; set; }
        public DbSet<FinalProduct> FinalProducts { get; set; }
        public DbSet<FinalProductComponent> FinalProductComponents { get; set; }
        public DbSet<IndirectCost> IndirectCosts { get; set; }

        public DbSet<OperationCost> OperationCosts { get; set; }
        public DbSet<OperationCostItem> OperationCostItems { get; set; }

        // ====== أوامر التشغيل ======
        public DbSet<OperationOrders> OperationOrders { get; set; }
        public DbSet<OperationOrderItem> OperationOrderItems { get; set; }

        // ====== أوامر البيع ======
        public DbSet<SalesOrder> SalesOrder { get; set; }
        public DbSet<SalesOrder> SalesOrders { get; set; }   // عشان errors CS1061
        public DbSet<SalesOrderItem> SalesOrderItem { get; set; }

        // ====== ✅ أقسام المبيعات (رئيسي + فرعي) ======
        public DbSet<SalesDepartment> SalesDepartments { get; set; }

        // ====== ✅ المناديب وتقييماتهم ======
        public DbSet<Salesman> Salesmen { get; set; }
        public DbSet<SalesmanReview> Reviews { get; set; }

        // ====== المواصفات الفنية لطلبات العملاء ======
        public DbSet<CustomerTechnicalSpecification> CustomerTechnicalSpecifications { get; set; }
        public DbSet<CustomerTechnicalSpecificationAttachment> CustomerTechnicalSpecificationAttachments { get; set; }


        // ====== سندات تسليم الأثاث ======
        public DbSet<FurnitureDeliveryVoucher> FurnitureDeliveryVouchers { get; set; }
        public DbSet<FurnitureDeliveryVoucherItem> FurnitureDeliveryVoucherItems { get; set; }

        // ====== ✅ عرض سعر (موديول جديد مستقل) ======
        public DbSet<Quotation> Quotations { get; set; }
        public DbSet<QuotationLine> QuotationLines { get; set; }

        // ✅ إيصالات قبض عروض الأسعار
        public DbSet<PaymentReceipt> PaymentReceipts { get; set; }

        // ====== المخزون / سندات الإضافة والصرف والتحويل ======
        public DbSet<StockInVoucher> StockInVouchers { get; set; }
        public DbSet<StockInVoucherItem> StockInVoucherItems { get; set; }

        public DbSet<StockOutVoucher> StockOutVouchers { get; set; }
        public DbSet<StockOutVoucherItem> StockOutVoucherItems { get; set; }

        public DbSet<StockTransfer> StockTransfers { get; set; }
        public DbSet<StockTransferItem> StockTransferItems { get; set; }

        public DbSet<WarehouseStock> WarehouseStocks { get; set; }

        // ====== فواتير الشراء ======
        public DbSet<PurchaseInvoice> PurchaseInvoices { get; set; }
        public DbSet<PurchaseInvoiceItem> PurchaseInvoiceItems { get; set; }
        public DbSet<InvoiceAttachment> InvoiceAttachments { get; set; }

        // ====== سندات مواد التشغيل ======
        public DbSet<MaterialIssue> MaterialIssues { get; set; }
        public DbSet<MaterialIssueLine> MaterialIssueLines { get; set; }

        // ====== الصيانة والمكينات ======
        public DbSet<MaintenanceMachine> MaintenanceMachines { get; set; }
        public DbSet<PreventiveMaintenanceTask> PreventiveMaintenanceTasks { get; set; }
        public DbSet<MaintenanceWorkOrder> MaintenanceWorkOrders { get; set; }
        public DbSet<SalesDailyReport> SalesDailyReports { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Unique report per representative per Saudi business day.
            modelBuilder.Entity<SalesDailyReport>(entity =>
            {
                entity.ToTable("SalesDailyReports");
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => new { x.SalesmanId, x.ReportDate }).IsUnique();
                entity.HasIndex(x => new { x.CreatedByUserId, x.ReportDate }).IsUnique();
                entity.Property(x => x.Sales).HasPrecision(18, 2);
                entity.Property(x => x.RepresentativeName).HasMaxLength(250);
                entity.HasOne(x => x.Salesman).WithMany().HasForeignKey(x => x.SalesmanId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            });

            // ====== منتجات موقع المصنع ======
            modelBuilder.Entity<WebsiteProduct>(entity =>
            {
                entity.ToTable("WebsiteProducts");
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => x.PublicId).IsUnique();
                entity.HasIndex(x => x.ProductCode).IsUnique();
                entity.HasIndex(x => x.SubCategoryId);

                entity.Property(x => x.ProductCode).HasMaxLength(100).IsRequired();
                entity.Property(x => x.Name).HasMaxLength(250).IsRequired();
                entity.Property(x => x.Price).HasPrecision(18, 2);
                entity.Property(x => x.Description).HasColumnType("longtext");
                entity.Property(x => x.Accessories).HasColumnType("longtext");
                entity.Property(x => x.ProductPageUrl).HasMaxLength(1000).IsRequired();

                entity.HasOne(x => x.SubCategory)
                    .WithMany()
                    .HasForeignKey(x => x.SubCategoryId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasMany(x => x.GalleryImages)
                    .WithOne(x => x.WebsiteProduct)
                    .HasForeignKey(x => x.WebsiteProductId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<WebsiteProductImage>(entity =>
            {
                entity.ToTable("WebsiteProductImages");
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => x.PublicId).IsUnique();
                entity.Property(x => x.ImageUrl).HasMaxLength(1000).IsRequired();
            });

            modelBuilder.Entity<FinalProductComponent>()
                .HasOne(c => c.FinalProduct)
                .WithMany(p => p.Components)
                .HasForeignKey(c => c.FinalProductId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<IndirectCost>()
                .HasOne(c => c.FinalProduct)
                .WithMany(p => p.IndirectCosts)
                .HasForeignKey(c => c.FinalProductId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<OperationOrderItem>()
                .HasOne(i => i.OperationOrder)
                .WithMany(o => o.Items)
                .HasForeignKey(i => i.OperationOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<OperationOrders>()
                .HasOne(o => o.Customer)
                .WithMany()
                .HasForeignKey(o => o.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<OperationOrders>()
                .HasIndex(o => o.OrderNumber)
                .IsUnique();

            // ✅ الربط الحقيقي الجديد: كل أمر تكلفة تابع لأمر إنتاج واحد بالظبط
            modelBuilder.Entity<OperationCost>()
                .HasOne(oc => oc.OperationOrder)
                .WithMany()
                .HasForeignKey(oc => oc.OperationOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<OperationCost>()
                .HasIndex(oc => oc.OperationOrderId)
                .IsUnique();

            modelBuilder.Entity<OperationCostItem>()
                .HasOne(i => i.OperationCost)
                .WithMany(o => o.Items)
                .HasForeignKey(i => i.OperationCostId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SalesOrder>(entity =>
            {
                entity.Property(o => o.SalesChannel)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(o => o.SalesDepartment)
                    .HasMaxLength(100)
                    .IsRequired(false);
            });

            modelBuilder.Entity<SalesOrderItem>()
                .HasOne(i => i.SalesOrder)
                .WithMany(o => o.Items)
                .HasForeignKey(i => i.SalesOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // Dynamic DB references for sales classification
            modelBuilder.Entity<SalesOrder>()
                .HasOne<Salesman>()
                .WithMany()
                .HasForeignKey(o => o.SalesmanId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SalesOrder>()
                .HasOne<SalesDepartment>()
                .WithMany()
                .HasForeignKey(o => o.SalesDepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SalesOrder>().HasIndex(o => o.SalesmanId);
            modelBuilder.Entity<SalesOrder>().HasIndex(o => o.SalesDepartmentId);

            // ====== ✅ أقسام المبيعات (جدول واحد بيمثل شجرة رئيسي/فرعي عن طريق ParentId) ======
            modelBuilder.Entity<SalesDepartment>(entity =>
            {
                entity.ToTable("SalesDepartments");
                entity.HasKey(d => d.Id);

                entity.Property(d => d.Code).HasMaxLength(50).IsRequired();
                entity.Property(d => d.Description).HasMaxLength(250).IsRequired();

                entity.HasIndex(d => d.Code).IsUnique();

                // Self-Reference: القسم الفرعي بياخد ParentId بيشاور على القسم الرئيسي
                entity.HasOne(d => d.Parent)
                    .WithMany(d => d.Children)
                    .HasForeignKey(d => d.ParentId)
                    .OnDelete(DeleteBehavior.Restrict); // منع حذف قسم رئيسي طالما تحته أقسام فرعية
            });

            // ====== ✅ المناديب (Salesmen) ======
            modelBuilder.Entity<Salesman>(entity =>
            {
                entity.ToTable("Salesmen");
                entity.HasKey(s => s.Id);

                entity.Property(s => s.Name).HasMaxLength(150).IsRequired();
                entity.Property(s => s.Role).HasMaxLength(100).IsRequired();
                entity.Property(s => s.MobileNumber).HasMaxLength(20).IsRequired();
                entity.Property(s => s.Photo).HasMaxLength(500);
                entity.Property(s => s.QrCodeImage).HasMaxLength(500);
                entity.Property(s => s.ProfileUrl).HasMaxLength(500);
            });

            // ====== ✅ ربط المناديب بالأقسام (Many-to-Many - مندوب واحد ممكن يشتغل في أكتر من قسم/تفريعة) ======
            modelBuilder.Entity<Salesman>()
                .HasMany(s => s.Departments)
                .WithMany(d => d.Salesmen)
                .UsingEntity<Dictionary<string, object>>(
                    "SalesmanDepartments",
                    j => j.HasOne<SalesDepartment>()
                        .WithMany()
                        .HasForeignKey("SalesDepartmentId")
                        .OnDelete(DeleteBehavior.Cascade),
                    j => j.HasOne<Salesman>()
                        .WithMany()
                        .HasForeignKey("SalesmanId")
                        .OnDelete(DeleteBehavior.Cascade),
                    j =>
                    {
                        j.ToTable("SalesmanDepartments");
                        j.HasKey("SalesmanId", "SalesDepartmentId");
                    });

            // ====== ✅ تقييمات المناديب (Reviews) ======
            modelBuilder.Entity<SalesmanReview>(entity =>
            {
                entity.ToTable("Reviews");
                entity.HasKey(r => r.Id);

                entity.Property(r => r.CustomerName).HasMaxLength(150).IsRequired();
                entity.Property(r => r.Rating).HasColumnType("decimal(2,1)").IsRequired();
                entity.Property(r => r.Comment).HasMaxLength(1000);
                entity.Property(r => r.ReviewDate).HasColumnType("date").IsRequired();

                entity.HasOne(r => r.Salesman)
                    .WithMany(s => s.Reviews)
                    .HasForeignKey(r => r.SalesmanId)
                    .OnDelete(DeleteBehavior.Cascade); // زي ما طلبت بالظبط: حذف المندوب يحذف تقييماته
            });


            modelBuilder.Entity<FurnitureDeliveryVoucher>(entity =>
            {
                entity.ToTable("FurnitureDeliveryVouchers");
                entity.HasKey(v => v.Id);
                entity.Property(v => v.VoucherNumber).HasMaxLength(50).IsRequired();
                entity.HasIndex(v => v.VoucherNumber).IsUnique();
                entity.Property(v => v.CustomerCode).HasMaxLength(100);
                entity.Property(v => v.CustomerName).HasMaxLength(250).IsRequired();
                entity.Property(v => v.CustomerMobile).HasMaxLength(50);
                entity.Property(v => v.CustomerAddress).HasMaxLength(500);
                entity.Property(v => v.ReceiverName).HasMaxLength(250);
                entity.Property(v => v.ReceiverSignature).HasColumnType("longtext");

                entity.HasMany(v => v.Items)
                    .WithOne(i => i.FurnitureDeliveryVoucher)
                    .HasForeignKey(i => i.FurnitureDeliveryVoucherId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<FurnitureDeliveryVoucherItem>(entity =>
            {
                entity.ToTable("FurnitureDeliveryVoucherItems");
                entity.HasKey(i => i.Id);
                entity.Property(i => i.ProductCode).HasMaxLength(100).IsRequired();
                entity.Property(i => i.ProductName).HasMaxLength(250).IsRequired();
                entity.Property(i => i.Quantity).HasPrecision(18, 3);
                entity.Property(i => i.UnitPrice).HasPrecision(18, 2);
                entity.Property(i => i.TotalPrice).HasPrecision(18, 2);
                entity.Property(i => i.Notes).HasMaxLength(1000);
                entity.Property(i => i.NotesDrawing).HasColumnType("longtext");
            });

            modelBuilder.Entity<MaterialIssueLine>()
                .HasOne(l => l.MaterialIssue)
                .WithMany(m => m.Lines)
                .HasForeignKey(l => l.MaterialIssueId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StockTransferItem>()
                .HasOne(i => i.StockTransfer)
                .WithMany(t => t.Items)
                .HasForeignKey(i => i.StockTransferId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StockInVoucherItem>()
                .HasOne(i => i.StockInVoucher)
                .WithMany(v => v.Items)
                .HasForeignKey(i => i.StockInVoucherId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StockInVoucherItem>()
                .HasOne(i => i.Product)
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StockInVoucherItem>()
                .HasOne(i => i.FinalProduct)
                .WithMany()
                .HasForeignKey(i => i.FinalProductId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<WarehouseStock>()
                .HasOne(ws => ws.Product)
                .WithMany()
                .HasForeignKey(ws => ws.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<WarehouseStock>()
                .HasOne(ws => ws.FinalProduct)
                .WithMany()
                .HasForeignKey(ws => ws.FinalProductId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StockOutVoucherItem>()
                .HasOne(i => i.StockOutVoucher)
                .WithMany(v => v.Items)
                .HasForeignKey(i => i.StockOutVoucherId)
                .OnDelete(DeleteBehavior.Cascade);

            // ====== ✅ Quotation -> Lines ======
            modelBuilder.Entity<Quotation>()
                .HasMany(q => q.Lines)
                .WithOne(l => l.Quotation)
                .HasForeignKey(l => l.QuotationId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Quotation>()
                .Property(q => q.TaxRate)
                .HasDefaultValue(0.15m);

            modelBuilder.Entity<Quotation>()
                .Property(q => q.CustomerType)
                .HasMaxLength(20)
                .HasDefaultValue("Individual");

            modelBuilder.Entity<Quotation>().Property(q => q.Street).HasMaxLength(200);
            modelBuilder.Entity<Quotation>().Property(q => q.District).HasMaxLength(150);
            modelBuilder.Entity<Quotation>().Property(q => q.City).HasMaxLength(150);
            modelBuilder.Entity<Quotation>().Property(q => q.Country).HasMaxLength(150);
            modelBuilder.Entity<Quotation>().Property(q => q.BuildingNumber).HasMaxLength(4);
            modelBuilder.Entity<Quotation>().Property(q => q.PostalCode).HasMaxLength(5);
            modelBuilder.Entity<Quotation>().Property(q => q.AdditionalNumber).HasMaxLength(4);

            // منشئ عرض السعر: Restrict حتى لا يؤدي حذف مستخدم إلى حذف عروض الأسعار.
            modelBuilder.Entity<Quotation>()
                .HasOne(q => q.CreatedByUser)
                .WithMany()
                .HasForeignKey(q => q.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Quotation>()
                .HasIndex(q => q.CreatedByUserId);

            modelBuilder.Entity<Quotation>()
                .HasOne<Salesman>()
                .WithMany()
                .HasForeignKey(q => q.SalesmanId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Quotation>().HasIndex(q => q.SalesmanId);

            // ====== المواصفات الفنية لطلبات العملاء ======
            modelBuilder.Entity<CustomerTechnicalSpecification>(entity =>
            {
                entity.ToTable("CustomerTechnicalSpecifications");
                entity.Property(x => x.AnswerRevision).IsConcurrencyToken().HasDefaultValue(0);
                entity.HasMany(x => x.Notes)
                    .WithOne(x => x.CustomerTechnicalSpecification)
                    .HasForeignKey(x => x.CustomerTechnicalSpecificationId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasMany(x => x.AnswerHistory)
                    .WithOne(x => x.CustomerTechnicalSpecification)
                    .HasForeignKey(x => x.CustomerTechnicalSpecificationId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => x.SalesOrderId).IsUnique();
                entity.HasIndex(x => x.OrderNumber).IsUnique();
                // Nullable keeps the first migration safe for existing rows;
                // MySQL permits multiple NULL values in a UNIQUE index.
                entity.HasIndex(x => x.RequestNumber).IsUnique();
                entity.HasIndex(x => x.CreatedByUserId);
                entity.HasIndex(x => x.SalesmanId);
                entity.Property(x => x.RepresentativeName).HasMaxLength(150).IsRequired();
                entity.Property(x => x.SignatureDataUrl).HasColumnType("longtext");
                entity.Property(x => x.Answer01).HasMaxLength(500);
                entity.Property(x => x.Answer02).HasMaxLength(500);
                entity.Property(x => x.Answer03).HasMaxLength(500);
                entity.Property(x => x.Answer04).HasMaxLength(500);
                entity.Property(x => x.Answer05).HasMaxLength(500);
                entity.Property(x => x.Answer06).HasMaxLength(500);
                entity.Property(x => x.Answer07).HasMaxLength(500);
                entity.Property(x => x.Answer08).HasMaxLength(500);
                entity.Property(x => x.Answer09).HasMaxLength(500);
                entity.Property(x => x.Answer10).HasMaxLength(500);
                entity.Property(x => x.Answer11).HasMaxLength(500);
                entity.Property(x => x.Answer12).HasMaxLength(500);
                entity.Property(x => x.Answer13).HasMaxLength(500);
                entity.Property(x => x.Answer14).HasMaxLength(500);
                entity.Property(x => x.Answer15).HasMaxLength(500);

                entity.HasOne(x => x.SalesOrder)
                    .WithMany()
                    .HasForeignKey(x => x.SalesOrderId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Salesman)
                    .WithMany()
                    .HasForeignKey(x => x.SalesmanId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.CreatedByUser)
                    .WithMany()
                    .HasForeignKey(x => x.CreatedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasMany(x => x.Attachments)
                    .WithOne(x => x.CustomerTechnicalSpecification)
                    .HasForeignKey(x => x.CustomerTechnicalSpecificationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<CustomerTechnicalSpecificationNote>(entity =>
            {
                entity.ToTable("CustomerTechnicalSpecificationNotes");
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => new { x.CustomerTechnicalSpecificationId, x.QuestionNumber });
                entity.Property(x => x.Text).HasMaxLength(2000).IsRequired();
                entity.Property(x => x.CreatedByUsername).HasMaxLength(256).IsRequired();
                entity.Property(x => x.ResolvedByUsername).HasMaxLength(256);
            });

            modelBuilder.Entity<CustomerTechnicalSpecificationAnswer>(entity =>
            {
                entity.ToTable("CustomerTechnicalSpecificationAnswers");
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => new { x.CustomerTechnicalSpecificationId, x.QuestionNumber });
                entity.Property(x => x.Answer).HasMaxLength(500).IsRequired();
                entity.Property(x => x.CreatedByUsername).HasMaxLength(256).IsRequired();
            });

            modelBuilder.Entity<CustomerTechnicalSpecificationAttachment>(entity =>
            {
                entity.ToTable("CustomerTechnicalSpecificationAttachments");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
                entity.Property(x => x.StoredFileName).HasMaxLength(255).IsRequired();
                entity.Property(x => x.ContentType).HasMaxLength(150).IsRequired();
                entity.Property(x => x.FileUrl).HasMaxLength(1000).IsRequired();
            });

            // ====== ✅ Quotation (1) <-> (1) PaymentReceipt ======
            modelBuilder.Entity<Quotation>()
                .HasOne(q => q.PaymentReceipt)
                .WithOne(r => r.Quotation)
                .HasForeignKey<PaymentReceipt>(r => r.QuotationId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PaymentReceipt>()
                .HasIndex(r => r.QuotationId)
                .IsUnique();


            // ====== الصيانة والمكينات ======
            // مهم جدًا: Azure MySQL عندك خزن أسماء الجداول lowercase
            // فبنثبت أسماء الجداول هنا عشان EF مايدورش على MaintenanceMachines بالحروف الكبيرة.
            modelBuilder.Entity<MaintenanceMachine>(entity =>
            {
                entity.ToTable("maintenancemachines");
                entity.HasKey(m => m.Id);
                entity.Property(m => m.AssetCode).HasMaxLength(50).IsRequired();
                entity.Property(m => m.AssetName).HasMaxLength(200).IsRequired();
                entity.Property(m => m.ResponsibleTechnician).HasMaxLength(150);
                entity.Property(m => m.Status).HasMaxLength(50).HasDefaultValue("نشط");
                entity.HasIndex(m => m.AssetCode).IsUnique();
            });

            modelBuilder.Entity<PreventiveMaintenanceTask>(entity =>
            {
                entity.ToTable("preventivemaintenancetasks");
                entity.HasKey(t => t.Id);
                entity.Property(t => t.TaskNumber).HasMaxLength(50).IsRequired();
                entity.Property(t => t.MaintenanceTaskType).HasMaxLength(250).IsRequired();
                entity.Property(t => t.Frequency).HasMaxLength(100);
                entity.Property(t => t.Status).HasMaxLength(50).HasDefaultValue("نشط");

                entity.HasOne(t => t.MaintenanceMachine)
                    .WithMany(m => m.PreventiveTasks)
                    .HasForeignKey(t => t.MaintenanceMachineId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<MaintenanceWorkOrder>(entity =>
            {
                entity.ToTable("maintenanceworkorders");
                entity.HasKey(w => w.Id);
                entity.Property(w => w.WorkOrderNumber).HasMaxLength(50).IsRequired();
                entity.Property(w => w.ProblemType).HasMaxLength(150);
                entity.Property(w => w.ProblemDescription).HasMaxLength(1000);
                entity.Property(w => w.FailureReason).HasMaxLength(1000);
                entity.Property(w => w.SpareParts).HasMaxLength(1000);
                entity.Property(w => w.Status).HasMaxLength(50).HasDefaultValue("مفتوح");
                entity.Property(w => w.ResponsibleTechnician).HasMaxLength(150);

                entity.HasOne(w => w.MaintenanceMachine)
                    .WithMany(m => m.WorkOrders)
                    .HasForeignKey(w => w.MaintenanceMachineId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ====== ✅ نظام المصادقة والتفويض ======

            // تكوين RolePermission (Composite Key)
            modelBuilder.Entity<RolePermission>()
                .HasKey(rp => new { rp.RoleId, rp.PermissionId });

            modelBuilder.Entity<RolePermission>()
                .HasOne(rp => rp.Role)
                .WithMany(r => r.RolePermissions)
                .HasForeignKey(rp => rp.RoleId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RolePermission>()
                .HasOne(rp => rp.Permission)
                .WithMany(p => p.RolePermissions)
                .HasForeignKey(rp => rp.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);

            // User -> Role
            modelBuilder.Entity<User>()
                .HasOne(u => u.Role)
                .WithMany(r => r.Users)
                .HasForeignKey(u => u.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            // AuditLog -> User
            modelBuilder.Entity<AuditLog>()
                .HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Username)
                .IsUnique();

            modelBuilder.Entity<RefreshToken>()
                .HasIndex(t => t.TokenHash)
                .IsUnique();

            modelBuilder.Entity<UserSession>()
                .HasIndex(s => s.SessionKey)
                .IsUnique();

            modelBuilder.Entity<UserActivity>()
                .HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<PasswordResetCode>()
                .HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);

        }
    }
}