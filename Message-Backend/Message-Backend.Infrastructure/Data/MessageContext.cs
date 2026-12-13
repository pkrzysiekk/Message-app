using Message_Backend.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Infrastructure.Data;

public class MessageContext : IdentityUserContext<User, int>
{
    public DbSet<Avatar> UserAvatar { get; set; }
    public DbSet<Message> Messages { get; set; }
    public DbSet<Friends> Friends { get; set; }
    public DbSet<Group> Groups { get; set; }
    public DbSet<Chat> Chats { get; set; }
    public DbSet<UserGroup> UserGroups { get; set; }
    public DbSet<UserChat> UserChats { get; set; }

    public MessageContext(DbContextOptions<MessageContext> options) : base(options) {}

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>().ToTable("User");
        modelBuilder.Entity<Message>().ToTable("Message");
        modelBuilder.Entity<Friends>().ToTable("Friends");
        modelBuilder.Entity<Group>().ToTable("Group");
        modelBuilder.Entity<Chat>().ToTable("Chat");
        modelBuilder.Entity<UserGroup>().ToTable("UserGroup");

        modelBuilder.Entity<Group>().Property(g => g.Name).HasMaxLength(Group.MaxNameLength);
        modelBuilder.Entity<Chat>().Property(c => c.Name).HasMaxLength(Chat.MaxNameLength);
        modelBuilder.Entity<Message>().Property(m => m.Type).HasMaxLength(50);

        modelBuilder.Entity<UserGroup>().HasKey(ug => new { ug.UserId, ug.GroupId });
        modelBuilder.Entity<UserGroup>()
            .HasOne(ug => ug.User).WithMany(u => u.UserGroups).HasForeignKey(ug => ug.UserId);
        modelBuilder.Entity<UserGroup>()
            .HasOne(ug => ug.Group).WithMany(g => g.UserGroups).HasForeignKey(ug => ug.GroupId);

        modelBuilder.Entity<Friends>()
            .HasOne(f => f.Friend).WithMany().HasForeignKey(f => f.FriendId);
        modelBuilder.Entity<Friends>()
            .HasOne(f => f.User).WithMany(u => u.Friends).HasForeignKey(f => f.UserId);
        // A unique index on the unordered pair (LEAST/GREATEST) is created in the PlanFixes migration.

        modelBuilder.Entity<Avatar>()
            .HasOne(a => a.User).WithOne(u => u.Avatar).HasForeignKey<Avatar>(a => a.UserId);

        modelBuilder.Entity<Message>()
            .HasOne(m => m.Sender).WithMany(u => u.Messages).HasForeignKey(m => m.SenderId)
            .OnDelete(DeleteBehavior.SetNull);      // keep the conversation when an account is deleted
        modelBuilder.Entity<Message>()
            .HasOne(m => m.Chat).WithMany(c => c.Messages).HasForeignKey(m => m.ChatId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Message>().HasIndex(m => new { m.ChatId, m.Id });

        modelBuilder.Entity<Chat>()
            .HasOne(c => c.Group).WithMany(g => g.Chats).HasForeignKey(c => c.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<UserChat>()
            .HasOne(uc => uc.Chat).WithMany(c => c.UserChats).HasForeignKey(uc => uc.ChatId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<UserChat>()
            .HasOne(uc => uc.User).WithMany().HasForeignKey(uc => uc.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<UserChat>()
            .HasOne(uc => uc.LastMessage).WithMany().HasForeignKey(uc => uc.LastMessageId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<UserChat>().HasIndex(c => new { c.UserId, c.ChatId }).IsUnique();
    }
}
