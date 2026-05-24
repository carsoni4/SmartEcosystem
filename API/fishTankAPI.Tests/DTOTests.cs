using System;
using FISHTANKAPI.DTO;
using Xunit;

namespace FISHTANKAPI.Tests.DTO
{
    public class DTOTests
    {
        private static readonly Random rand = new Random();
        private readonly double phValue = rand.NextDouble();
        private readonly double turbValue = rand.NextDouble();
        private readonly double oxygenValue = rand.NextDouble();
        private readonly double tempValue = rand.NextDouble();

        [Fact]
        public void CanCreatePostDTO()
        {
            var dto = new postDTO
            {
                phValue = phValue,
                turbValue = turbValue,
                oxygenValue = oxygenValue,
                tempValue = tempValue
            };

            Assert.Equal(phValue, dto.phValue);
            Assert.Equal(turbValue, dto.turbValue);
            Assert.Equal(oxygenValue, dto.oxygenValue);
            Assert.Equal(tempValue, dto.tempValue);
        }
    }
}
