using FluentAssertions;
using FISHTANKAPI.Helper;

namespace FISHTANKAPI.Tests.Helpers
{
    public class ImageHelperTests
    {
        [Fact]
        public void TryValidateBase64Image_Null_ReturnsFalse()
        {
            var result = ImageHelper.TryValidateBase64Image(null, out var error);

            result.Should().BeFalse();
            error.Should().Be("Empty image");
        }

        [Fact]
        public void TryValidateBase64Image_EmptyString_ReturnsFalse()
        {
            var result = ImageHelper.TryValidateBase64Image("", out var error);

            result.Should().BeFalse();
            error.Should().Be("Empty image");
        }

        [Fact]
        public void TryValidateBase64Image_Whitespace_ReturnsFalse()
        {
            var result = ImageHelper.TryValidateBase64Image("   ", out var error);

            result.Should().BeFalse();
            error.Should().Be("Empty image");
        }

        [Fact]
        public void TryValidateBase64Image_InvalidBase64_ReturnsFalse()
        {
            var result = ImageHelper.TryValidateBase64Image("not-base64!!!", out var error);

            result.Should().BeFalse();
            error.Should().Be("Invalid Base64");
        }

        [Fact]
        public void TryValidateBase64Image_DataUriPrefix_InvalidPayload_ReturnsFalse()
        {
            var result = ImageHelper.TryValidateBase64Image("data:image/png;base64,not-base64!!!", out var error);

            result.Should().BeFalse();
            error.Should().Be("Invalid Base64");
        }

        [Fact]
        public void TryValidateBase64Image_TooShort_ReturnsFalse()
        {
            var bytes = new byte[] { 0x01, 0x02, 0x03 };
            var base64 = Convert.ToBase64String(bytes);

            var result = ImageHelper.TryValidateBase64Image(base64, out var error);

            result.Should().BeFalse();
            error.Should().Be("Invalid image");
        }

        [Fact]
        public void TryValidateBase64Image_ValidPng_ReturnsTrue()
        {
            var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x00 };
            var base64 = Convert.ToBase64String(bytes);

            var result = ImageHelper.TryValidateBase64Image(base64, out var error);

            result.Should().BeTrue();
            error.Should().BeNull();
        }

        [Fact]
        public void TryValidateBase64Image_ValidPng_WithDataUriPrefix_ReturnsTrue()
        {
            var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x00 };
            var base64 = "data:image/png;base64," + Convert.ToBase64String(bytes);

            var result = ImageHelper.TryValidateBase64Image(base64, out var error);

            result.Should().BeTrue();
            error.Should().BeNull();
        }

        [Fact]
        public void TryValidateBase64Image_ValidJpeg_ReturnsTrue()
        {
            var bytes = new byte[] { 0xFF, 0xD8, 0xFF, 0x00 };
            var base64 = Convert.ToBase64String(bytes);

            var result = ImageHelper.TryValidateBase64Image(base64, out var error);

            result.Should().BeTrue();
            error.Should().BeNull();
        }

        [Fact]
        public void TryValidateBase64Image_Gif_ReturnsFalse()
        {
            var bytes = new byte[] { 0x47, 0x49, 0x46, 0x38, 0x00 };
            var base64 = Convert.ToBase64String(bytes);

            var result = ImageHelper.TryValidateBase64Image(base64, out var error);

            result.Should().BeFalse();
            error.Should().Be("Unsupported image format");
        }

        [Fact]
        public void TryValidateBase64Image_UnsupportedSignature_ReturnsFalse()
        {
            var bytes = new byte[] { 0x42, 0x4D, 0x00, 0x00, 0x00 }; // BMP-ish
            var base64 = Convert.ToBase64String(bytes);

            var result = ImageHelper.TryValidateBase64Image(base64, out var error);

            result.Should().BeFalse();
            error.Should().Be("Unsupported image format");
        }

        [Fact]
        public void TryValidateBase64Image_TooLarge_ReturnsFalse()
        {
            var bytes = new byte[(50 * 1024 * 1024) + 1];
            bytes[0] = 0x89;
            bytes[1] = 0x50;
            bytes[2] = 0x4E;
            bytes[3] = 0x47;

            var base64 = Convert.ToBase64String(bytes);

            var result = ImageHelper.TryValidateBase64Image(base64, out var error);

            result.Should().BeFalse();
            error.Should().Be("Image too large");
        }
    }
}