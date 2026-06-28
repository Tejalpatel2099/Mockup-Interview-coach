using NUnit.Framework;
using MockUp.Models;

namespace MockUp.Tests.Models
{

    /// <summary>
    /// Unit tests for the SubscriptionTier model. 
    /// Validates default values and property assignment behavior of SubscriptionTier class.
    /// </summary>
    public class SubscriptionTierTests
    {
        #region TestSetup

        // SubscriptionTier instance used for testing
        private SubscriptionTier _tier;


        /// <summary>
        /// Initializes a new instance of SubscriptionTier before each test to ensure a clean state.
        /// </summary>
        [SetUp]
        public void TestInitialize()
        {
            _tier = new SubscriptionTier();
        }

        #endregion TestSetup

        #region DefaultValues

        /// <summary>
        /// Verifies that a newly created SubscriptionTier has an Id of zero by default, 
        /// indicating it has not been assigned a value yet.
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_Id_Of_Zero()
        {
            //Act
            var actualId = _tier.Id;

            //Assert 
            Assert.AreEqual(0, actualId);
        }

        /// <summary>
        /// verifies that a newly created SubscriptionTier has an empty string for the Name property by default,
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_Empty_Name()
        {
            //Arrange

            //Act
            var actualName = _tier.Name;

            // Assert
            Assert.AreEqual(string.Empty, actualName);
        }

        /// <summary>
        /// Verifies that description is initialized to an empty string by default, 
        /// ensuring that new SubscriptionTier instances start with a blank description.
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_Empty_Description()
        {
            //Act 
            var actualDescription = _tier.Description;

            // Arrange 
            Assert.AreEqual(string.Empty, actualDescription);
        }

        /// <summary>
        /// Verifies that the MonthlyPrice property of a newly created SubscriptionTier is initialized to zero by default,
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_Zero_MonthlyPrice()
        {
            //Act
            var actualPrice = _tier.MonthlyPrice;

            //Assert
            Assert.AreEqual(0m, actualPrice);
        }

        /// <summary>
        /// Verifies that IsPopular flag is false by default.
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_IsPopular_False()
        {
            // Act
            var actualIsPopular = _tier.IsPopular;

            // Assert
            Assert.AreEqual(false, actualIsPopular);
        }

        /// <summary>
        /// Verifies that IsPreselected flag is false by default,
        /// indicating that new SubscriptionTier instances are not preselected unless explicitly set.
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_IsPreselected_False()
        {
            //Act
            var actualIsPreselected = _tier.IsPreselected;

            // Assert
            Assert.AreEqual(false, actualIsPreselected);
        }

        /// <summary>
        /// verifies that MaxJobAnalyses is initialized to zero by default, 
        /// ensuring that new SubscriptionTier instances start with no job analyses allowed until explicitly set.
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_Zero_MaxJobAnalyses()
        {
            // Act 
            var actual = _tier.MaxJobAnalyses;

            //Assert
            Assert.AreEqual(0, actual);
        }

        /// <summary>
        /// verifies that MaxCompanyBriefs is initialized to zero by default.
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_Zero_MaxCompanyBriefs()
        {
            // Act 
            var actual = _tier.MaxCompanyBriefs;

            // Assert
            Assert.AreEqual(0, actual);
        }

        /// <summary>
        /// verifies that MaxVoiceInterviews is initialized to zero by default.
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_Zero_MaxVoiceInterviews()
        {
            // Act 
            var actual = _tier.MaxVoiceInterviews;

            // Assert
            Assert.AreEqual(0, actual);
        }

        /// <summary>
        /// Verifies that feedback level is initialized to an empty string by default,
        /// </summary>
        [Test]
        public void Default_Tier_Should_Have_Empty_FeedbackLevel()
        {
            // Act
            var actual = _tier.FeedbackLevel;

            // Assert
            Assert.AreEqual(string.Empty, actual);
        }

        #endregion DefaultValues

        #region PropertyAssignment

        /// <summary>
        /// Verifies that the Id property can be set and retrieved correctly.
        /// When a valid integer value is assigned to the Id property,
        /// </summary>
        [Test]
        public void Id_Set_Valid_Should_Return_Same_Value()
        {
            // Arrange
            const int expectedId = 42;

            // Act
            _tier.Id = expectedId;

            // Assert
            Assert.AreEqual(expectedId, _tier.Id);
        }

        /// <summary>
        /// verifies that the Name property can be set and retrieved correctly.
        /// </summary>
        [Test]
        public void Name_Set_Valid_Should_Return_Same_Value()
        {
            // Arrange
            const string expectedName = "Premium";

            // Act
            _tier.Name = expectedName;

            // Assert
            Assert.AreEqual(expectedName, _tier.Name);
        }

        /// <summary>
        /// Verifies that the Description property can be set and retrieved correctly.
        /// </summary>
        [Test]
        public void Description_Set_Valid_Should_Return_Same_Value()
        {
            // Arrange
            const string expectedDescription = "Best value plan";

            // Act
            _tier.Description = expectedDescription;

            // Assert
            Assert.AreEqual(expectedDescription, _tier.Description);
        }

        /// <summary>
        /// Verifies that the MonthlyPrice property can be set and retrieved correctly.
        /// </summary>
        [Test]
        public void MonthlyPrice_Set_Valid_Should_Return_Same_Value()
        {
            // Arrange
            const decimal expectedPrice = 19.99m;

            // Act
            _tier.MonthlyPrice = expectedPrice;

            // Assert
            Assert.AreEqual(expectedPrice, _tier.MonthlyPrice);
        }

        /// <summary>
        /// verifies that the IsPopular property can be set to true and retrieved correctly,
        /// </summary>
        [Test]
        public void IsPopular_Set_True_Should_Return_True()
        {
            // Act
            _tier.IsPopular = true;

            // Assert
            Assert.AreEqual(true, _tier.IsPopular);
        }

        /// <summary>
        /// verifies that the IsPreselected property can be set to true and retrieved correctly,
        /// </summary>
        [Test]
        public void IsPreselected_Set_True_Should_Return_True()
        {
            // Act
            _tier.IsPreselected = true;

            // Assert
            Assert.AreEqual(true, _tier.IsPreselected);
        }

        /// <summary>
        /// Verifies that the MaxJobAnalyses property can be set and retrieved correctly.
        /// </summary>
        [Test]
        public void MaxJobAnalyses_Set_Valid_Should_Return_Same_Value()
        {
            // Arrange
            const int expected = 10;

            // Act
            _tier.MaxJobAnalyses = expected;

            // Assert
            Assert.AreEqual(expected, _tier.MaxJobAnalyses);
        }

        /// <summary>
        /// verifies that the MaxCompanyBriefs property can be set and retrieved correctly.
        /// </summary>
        [Test]
        public void MaxCompanyBriefs_Set_Valid_Should_Return_Same_Value()
        {
            // Arrange
            const int expected = 5;

            // Act
            _tier.MaxCompanyBriefs = expected;

            // Assert
            Assert.AreEqual(expected, _tier.MaxCompanyBriefs);
        }

        /// <summary>
        /// verifies that the MaxVoiceInterviews property can be set and retrieved correctly.
        /// </summary>
        [Test]
        public void MaxVoiceInterviews_Set_Valid_Should_Return_Same_Value()
        {
            // Arrange
            const int expected = 3;

            // Act
            _tier.MaxVoiceInterviews = expected;

            // Assert
            Assert.AreEqual(expected, _tier.MaxVoiceInterviews);
        }

        /// <summary>
        /// verifies that the FeedbackLevel property can be set and retrieved correctly.
        /// </summary>
        [Test]
        public void FeedbackLevel_Set_Valid_Should_Return_Same_Value()
        {
            // Arrange
            const string expected = "Standard";

            // Act
            _tier.FeedbackLevel = expected;

            // Assert
            Assert.AreEqual(expected, _tier.FeedbackLevel);
        }

        #endregion PropertyAssignment
    }
}