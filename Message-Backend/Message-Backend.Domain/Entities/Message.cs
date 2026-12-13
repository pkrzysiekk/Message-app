using Message_Backend.Domain.Interfaces;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Domain.Entities;

public class Message : IEntity<long>
{
    public long Id { get; set; }
    public int ChatId { get; set; }
    /// <summary>Null once the sender deleted their account (the message itself is kept).</summary>
    public int? SenderId { get; set; }
    public required string Type { get; set; }
    public MessageStatus Status { get; set; }
    public DateTime SentAt { get; set; }
    public byte[] Content { get; set; } = [];

    public Chat Chat { get; set; } = null!;
    public User? Sender { get; set; }

    public const string DeletedMessageText = "Message Deleted";

    public void MarkDeleted()
    {
        if (Status is MessageStatus.Deleted)
            throw new Exceptions.EntityAlreadyDeleted("Message is already deleted");
        Status = MessageStatus.Deleted;
        Content = System.Text.Encoding.UTF8.GetBytes(DeletedMessageText);
        Type = MessageTypes.Text;
    }

    public void Edit(byte[] content)
    {
        if (Status is MessageStatus.Deleted)
            throw new Exceptions.EntityAlreadyDeleted("A deleted message can't be edited");
        if (Type != MessageTypes.Text)
            throw new Exceptions.InvalidRequestException("Only text messages can be edited");
        Content = content;
        Status = MessageStatus.Edited;
    }
}
