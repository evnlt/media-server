using Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.EntityConfigurations;

public sealed class MediaAudioTrackEntityConfiguration : IEntityTypeConfiguration<MediaAudioTrackEntity>
{
    public void Configure(EntityTypeBuilder<MediaAudioTrackEntity> builder)
    {
        builder.HasKey(x => new { x.MediaFileId, x.StreamIndex });

        builder.Property(x => x.Language)
            .HasMaxLength(MediaAudioTrackEntity.TextMaxLength);

        builder.Property(x => x.Title)
            .HasMaxLength(MediaAudioTrackEntity.TextMaxLength);

        builder.Property(x => x.Codec)
            .HasMaxLength(MediaAudioTrackEntity.TextMaxLength);
    }
}
