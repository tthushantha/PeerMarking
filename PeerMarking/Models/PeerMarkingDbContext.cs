using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace PeerMarking.Models;

public partial class PeerMarkingDbContext : DbContext
{
    public PeerMarkingDbContext()
    {
    }

    public PeerMarkingDbContext(DbContextOptions<PeerMarkingDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Batch> Batches { get; set; }

    public virtual DbSet<Lecturer> Lecturers { get; set; }

    public virtual DbSet<LecturerAuth> LecturerAuths { get; set; }

    public virtual DbSet<Mark> Marks { get; set; }

    public virtual DbSet<PresentationSession> PresentationSessions { get; set; }

    public virtual DbSet<Rubric> Rubrics { get; set; }

    public virtual DbSet<RubricCriterion> RubricCriteria { get; set; }

    public virtual DbSet<SelectedMarker> SelectedMarkers { get; set; }

    public virtual DbSet<Student> Students { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
        => optionsBuilder.UseSqlServer("Data Source=20242936-THILINA;Initial Catalog=PeerMarking;Integrated Security=True;Encrypt=False;TrustServerCertificate=True;");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Batch>(entity =>
        {
            entity.HasKey(e => e.BatchId).HasName("PK__Batch__5D55CE3821CE3EAD");

            entity.ToTable("Batch");

            entity.Property(e => e.BatchId).HasColumnName("BatchID");
            entity.Property(e => e.BatchName).HasMaxLength(100);
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
        });

        modelBuilder.Entity<Lecturer>(entity =>
        {
            entity.HasKey(e => e.LecturerId).HasName("PK__Lecturer__5A78B91D71721C00");

            entity.ToTable("Lecturer");

            entity.HasIndex(e => e.Email, "UQ__Lecturer__A9D1053473403EE6").IsUnique();

            entity.Property(e => e.LecturerId).HasColumnName("LecturerID");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.Email).HasMaxLength(255);
            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LastName).HasMaxLength(100);
        });

        modelBuilder.Entity<LecturerAuth>(entity =>
        {
            entity.HasKey(e => e.AuthId).HasName("PK__Lecturer__12C15D331B8A5207");

            entity.ToTable("LecturerAuth");

            entity.HasIndex(e => e.IsActive, "IX_LecturerAuth_IsActive").HasFilter("([IsActive]=(1))");

            entity.HasIndex(e => e.LecturerId, "IX_LecturerAuth_LecturerID").IsUnique();

            entity.HasIndex(e => e.Username, "IX_LecturerAuth_Username").IsUnique();

            entity.HasIndex(e => e.Username, "UQ__Lecturer__536C85E4555E00F6").IsUnique();

            entity.HasIndex(e => e.LecturerId, "UQ__Lecturer__5A78B91C163C0454").IsUnique();

            entity.Property(e => e.AuthId).HasColumnName("AuthID");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LastLoginAt).HasColumnType("datetime");
            entity.Property(e => e.LecturerId).HasColumnName("LecturerID");
            entity.Property(e => e.LockedUntil).HasColumnType("datetime");
            entity.Property(e => e.PasswordChangedAt).HasColumnType("datetime");
            entity.Property(e => e.PasswordHash).HasMaxLength(255);
            entity.Property(e => e.Username).HasMaxLength(100);

            entity.HasOne(d => d.Lecturer).WithOne(p => p.LecturerAuth)
                .HasForeignKey<LecturerAuth>(d => d.LecturerId)
                .HasConstraintName("FK_LecturerAuth_Lecturer");
        });

        modelBuilder.Entity<Mark>(entity =>
        {
            entity.HasKey(e => e.MarkId).HasName("PK__Mark__4E30D346F36D2F0C");

            entity.ToTable("Mark");

            entity.HasIndex(e => new { e.SessionId, e.CriteriaId, e.MarkedBy, e.MarkerType }, "UQ_Mark_Per_Marker").IsUnique();

            entity.Property(e => e.MarkId).HasColumnName("MarkID");
            entity.Property(e => e.CriteriaId).HasColumnName("CriteriaID");
            entity.Property(e => e.MarkerType).HasMaxLength(10);
            entity.Property(e => e.SessionId).HasColumnName("SessionID");
            entity.Property(e => e.SubmittedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");

            entity.HasOne(d => d.Criteria).WithMany(p => p.Marks)
                .HasForeignKey(d => d.CriteriaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Mark_Criteria");

            entity.HasOne(d => d.Session).WithMany(p => p.Marks)
                .HasForeignKey(d => d.SessionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Mark_Session");
        });

        modelBuilder.Entity<PresentationSession>(entity =>
        {
            entity.HasKey(e => e.SessionId).HasName("PK__Presenta__C9F4927093066FFE");

            entity.ToTable("PresentationSession");

            entity.Property(e => e.SessionId).HasColumnName("SessionID");
            entity.Property(e => e.BatchId).HasColumnName("BatchID");
            entity.Property(e => e.LecturerId).HasColumnName("LecturerID");
            entity.Property(e => e.RubricId).HasColumnName("RubricID");

            entity.HasOne(d => d.Batch).WithMany(p => p.PresentationSessions)
                .HasForeignKey(d => d.BatchId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Session_Batch");

            entity.HasOne(d => d.Lecturer).WithMany(p => p.PresentationSessions)
                .HasForeignKey(d => d.LecturerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Session_Lecturer");

            entity.HasOne(d => d.Rubric).WithMany(p => p.PresentationSessions)
                .HasForeignKey(d => d.RubricId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Session_Rubric");
        });

        modelBuilder.Entity<Rubric>(entity =>
        {
            entity.HasKey(e => e.RubricId).HasName("PK__Rubric__8F6D07616CCDCAC9");

            entity.ToTable("Rubric");

            entity.Property(e => e.RubricId).HasColumnName("RubricID");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(CONVERT([date],getdate()))");
            entity.Property(e => e.RubricName).HasMaxLength(200);

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.Rubrics)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Rubric_Lecturer");
        });

        modelBuilder.Entity<RubricCriterion>(entity =>
        {
            entity.HasKey(e => e.CriteriaId).HasName("PK__RubricCr__FE6ADB2D3B538879");

            entity.Property(e => e.CriteriaId).HasColumnName("CriteriaID");
            entity.Property(e => e.CriteriaName).HasMaxLength(200);
            entity.Property(e => e.RubricId).HasColumnName("RubricID");

            entity.HasOne(d => d.Rubric).WithMany(p => p.RubricCriteria)
                .HasForeignKey(d => d.RubricId)
                .HasConstraintName("FK_RubricCriteria_Rubric");
        });

        modelBuilder.Entity<SelectedMarker>(entity =>
        {
            entity.HasKey(e => e.MarkerId).HasName("PK__Selected__743D92BD64EDEFEC");

            entity.ToTable("SelectedMarker");

            entity.HasIndex(e => new { e.SessionId, e.StudentId }, "UQ_Marker_Session_Student").IsUnique();

            entity.HasIndex(e => e.TempUsername, "UQ__Selected__3800D9DDEC65F6D1").IsUnique();

            entity.Property(e => e.MarkerId).HasColumnName("MarkerID");
            entity.Property(e => e.AssignedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.SessionId).HasColumnName("SessionID");
            entity.Property(e => e.StudentId).HasColumnName("StudentID");
            entity.Property(e => e.TempPassword).HasMaxLength(255);
            entity.Property(e => e.TempUsername).HasMaxLength(100);
            entity.Property(e => e.UsedAt).HasColumnType("datetime");

            entity.HasOne(d => d.Session).WithMany(p => p.SelectedMarkers)
                .HasForeignKey(d => d.SessionId)
                .HasConstraintName("FK_Marker_Session");

            entity.HasOne(d => d.Student).WithMany(p => p.SelectedMarkers)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Marker_Student");
        });

        modelBuilder.Entity<Student>(entity =>
        {
            entity.HasKey(e => e.StudentId).HasName("PK__Student__32C52A79D9875F7F");

            entity.ToTable("Student");

            entity.HasIndex(e => e.Email, "UQ__Student__A9D105347707ABD9").IsUnique();

            entity.Property(e => e.StudentId)
                .ValueGeneratedNever()
                .HasColumnName("StudentID");
            entity.Property(e => e.BatchId).HasColumnName("BatchID");
            entity.Property(e => e.Email).HasMaxLength(255);
            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.ImportedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.LastName).HasMaxLength(100);

            entity.HasOne(d => d.Batch).WithMany(p => p.Students)
                .HasForeignKey(d => d.BatchId)
                .HasConstraintName("FK_Student_Batch");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
