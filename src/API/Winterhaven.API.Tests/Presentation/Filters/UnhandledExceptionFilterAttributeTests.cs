using System;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.API.Presentation.Filters;

namespace Winterhaven.API.Tests.Presentation.Filters;

[TestFixture]
internal sealed class UnhandledExceptionFilterAttributeTests
{
    private ActionContext actionContext;

    private ActionDescriptor actionDescriptor;

    private ExceptionContext exceptionContext;

    private UnhandledExceptionFilterAttribute filterAttribute;

    private HttpContext httpContext;

    private ILogger<UnhandledExceptionFilterAttribute> logger;

    private RouteData routeData;

    [Test]
    public void ClassShouldHaveAttributeUsageAttributeAttached()
    {
        // Arrange
        var type = typeof(UnhandledExceptionFilterAttribute);
        var attribute = type.GetCustomAttribute<AttributeUsageAttribute>();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(attribute, Is.Not.Null);
            Assert.That(attribute.AllowMultiple, Is.True);
            Assert.That(attribute.Inherited, Is.True);
            Assert.That(attribute.ValidOn, Is.EqualTo(AttributeTargets.Class | AttributeTargets.Method));
        }
    }

    [Test]
    public void ConstructorShouldNotThrowExceptionWhenInvoked()
    {
        // Act and assert
        Assert.DoesNotThrow(() => new UnhandledExceptionFilterAttribute(this.logger));
    }

    [Test]
    public void OnExceptionShouldNotReturnObjectResultWhenExceptionHandled()
    {
        // Arrange
        this.exceptionContext.ExceptionHandled = true;

        // Act
        this.filterAttribute.OnException(this.exceptionContext);

        // Assert
        Assert.That(this.exceptionContext.Result, Is.Null);
    }

    [Test]
    public void OnExceptionShouldNotReturnObjectResultWhenExceptionIsNotNotFoundException()
    {
        // Arrange
        this.exceptionContext.Exception = new InvalidOperationException();

        // Act
        this.filterAttribute.OnException(this.exceptionContext);

        // Assert
        Assert.That(this.exceptionContext.Result, Is.Not.TypeOf<InvalidOperationException>());
    }

    [Test]
    public void OnExceptionShouldReturnProblemDetailsWhenExceptionIsAnyException()
    {
        // Arrange
        const string message = "An unexpected error occurred. Please try again later.";
        this.exceptionContext.Exception = new InvalidOperationException();

        // Act
        this.filterAttribute.OnException(this.exceptionContext);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(this.exceptionContext.Result, Is.TypeOf<ObjectResult>());

            var objectResult = this.exceptionContext.Result as ObjectResult;
            var problemDetails = objectResult.Value as ProblemDetails;

            Assert.That(problemDetails.Type, Is.EqualTo("https://datatracker.ietf.org/doc/html/rfc7231#section-6.6.1"));
            Assert.That(problemDetails.Title, Is.EqualTo("Internal Server Error"));
            Assert.That(problemDetails.Detail, Is.EqualTo(message));
            Assert.That(problemDetails.Status, Is.EqualTo(StatusCodes.Status500InternalServerError));
        }
    }

    [Test]
    public void OnExceptionShouldSetExceptionHandledToTrueWhenExceptionIsNotFoundException()
    {
        // Arrange
        this.exceptionContext.Exception = new InvalidOperationException();

        // Act
        this.filterAttribute.OnException(this.exceptionContext);

        // Assert
        Assert.That(this.exceptionContext.ExceptionHandled, Is.True);
    }

    [Test]
    public void OnExceptionShouldThrowArgumentNullExceptionWhenContextIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => this.filterAttribute.OnException(null));
    }

    [SetUp]
    public void SetUp()
    {
        this.httpContext = new DefaultHttpContext();
        this.routeData = new RouteData();
        this.actionDescriptor = Substitute.For<ActionDescriptor>();
        this.actionContext = new ActionContext(this.httpContext, this.routeData, this.actionDescriptor);
        this.exceptionContext = new ExceptionContext(this.actionContext, Array.Empty<IFilterMetadata>());
        this.logger = Substitute.For<ILogger<UnhandledExceptionFilterAttribute>>();

        this.filterAttribute = new UnhandledExceptionFilterAttribute(this.logger);
    }
}
