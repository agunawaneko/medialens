using System;
using System.Collections.Generic;
using System.Globalization;
using Jellyfin.Plugin.WokeJellyfinPro;
using Jellyfin.Plugin.WokeJellyfinPro.Controllers;
using SkiaSharp;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Renders a WokeJellyfinPro badge onto a poster image using SkiaSharp.
/// </summary>
public sealed class ImageOverlayService : IImageOverlayService
{
    /// <inheritdoc />
    public byte[]? Overlay(byte[] sourceImage, WokeScoreResponse? score, PluginConfiguration config)
    {
        if (sourceImage is null || sourceImage.Length == 0)
        {
            return null;
        }

        if (config is null || !config.EnablePosterOverlay)
        {
            return null;
        }

        var found = score?.Found == true && score.Score.HasValue;
        if (!found && !config.ShowUnscored)
        {
            return null;
        }

        try
        {
            using var image = SKImage.FromEncodedData(sourceImage);
            if (image is null)
            {
                return null;
            }

            var info = new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info);
            var canvas = surface.Canvas;
            canvas.DrawImage(image, 0, 0);
            DrawBadge(canvas, image.Width, image.Height, score, found, config);

            using var snapshot = surface.Snapshot();
            var format = DetectFormat(sourceImage);
            using var data = snapshot.Encode(format, 90);
            return data?.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private static void DrawBadge(SKCanvas canvas, int width, int height, WokeScoreResponse? score, bool found, PluginConfiguration config)
    {
        var fontSize = Math.Max(12f, width / 12f);
        var padding = fontSize * 0.35f;
        var gap = fontSize * 0.18f;
        var margin = fontSize * 0.35f;
        var badgeHeight = fontSize + (padding * 2f);
        var radius = badgeHeight / 2f;

        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            TextSize = fontSize,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) ?? SKTypeface.Default,
            FakeBoldText = true
        };

        var x = margin;
        foreach (var segment in BuildSegments(score, found, config))
        {
            var badgeWidth = textPaint.MeasureText(segment.Text) + (padding * 2f);
            var rect = new SKRect(x, margin, x + badgeWidth, margin + badgeHeight);

            using (var fillPaint = new SKPaint
            {
                Color = segment.Background,
                IsAntialias = true,
                Style = SKPaintStyle.Fill
            })
            {
                canvas.DrawRoundRect(rect, radius, radius, fillPaint);
            }

            using (var borderPaint = new SKPaint
            {
                Color = new SKColor(255, 255, 255, 60),
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1f
            })
            {
                canvas.DrawRoundRect(rect, radius, radius, borderPaint);
            }

            var textX = rect.Left + padding;
            var textY = rect.Top + ((rect.Height + fontSize) / 2f) - 2f;
            canvas.DrawText(segment.Text, textX, textY, textPaint);

            x += badgeWidth + gap;
        }
    }

    /// <summary>
    /// One pill per rating, each with its own background: w&lt;woke&gt;, i&lt;IMDb&gt; and
    /// c&lt;Jellyfin rating&gt;. The Woke score keeps its red/amber/green scale; the
    /// critic and community ratings are red from 7 and green at 6 or below.
    /// </summary>
    private static List<BadgeSegment> BuildSegments(WokeScoreResponse? score, bool found, PluginConfiguration config)
    {
        var segments = new List<BadgeSegment>();
        if (!found || score is null || !score.Score.HasValue)
        {
            segments.Add(new BadgeSegment("N/A", new SKColor(90, 90, 90, 200)));
            return segments;
        }

        var woke = score.Score.Value;
        segments.Add(new BadgeSegment("w" + woke.ToString(CultureInfo.InvariantCulture), WokeBackground(woke)));

        if (score.ImdbScore is double imdb && imdb > 0)
        {
            segments.Add(new BadgeSegment("i" + FormatRating(imdb), RatingBackground(imdb)));
        }

        // The "Also show community ratings" setting controls this chip only.
        if (score.CommunityRating is double community && community > 0 && config.ShowImdbScore)
        {
            var rounded = (int)Math.Round(community);
            segments.Add(new BadgeSegment("c" + rounded.ToString(CultureInfo.InvariantCulture), RatingBackground(rounded)));
        }

        return segments;
    }

    private static SKColor WokeBackground(int score)
    {
        if (score >= 7)
        {
            return new SKColor(178, 34, 34, 210);
        }

        return score >= 4 ? new SKColor(184, 134, 11, 210) : new SKColor(34, 139, 34, 210);
    }

    private static SKColor RatingBackground(double rating)
    {
        return rating >= 7 ? new SKColor(34, 139, 34, 210) : new SKColor(178, 34, 34, 210);
    }

    private static string FormatRating(double rating)
    {
        return rating % 1 == 0
            ? ((int)rating).ToString(CultureInfo.InvariantCulture)
            : rating.ToString("0.#", CultureInfo.InvariantCulture);
    }

    private sealed record BadgeSegment(string Text, SKColor Background);

    private static SKEncodedImageFormat DetectFormat(byte[] bytes)
    {
        if (bytes.Length >= 8
            && bytes[0] == 0x89
            && bytes[1] == 0x50
            && bytes[2] == 0x4E
            && bytes[3] == 0x47)
        {
            return SKEncodedImageFormat.Png;
        }

        return SKEncodedImageFormat.Jpeg;
    }
}
