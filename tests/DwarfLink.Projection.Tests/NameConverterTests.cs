using Xunit;

namespace DwarfLink.Projection.Tests;

/// <summary>Tests of <see cref="NameConverter"/>.</summary>
public sealed class NameConverterTests
{
    /// <summary>Names are split at underscores, case changes and abbreviations.</summary>
    /// <param name="name">The C name.</param>
    /// <param name="pascal">The name in Pascal case.</param>
    /// <param name="camel">The name in camel case.</param>
    /// <param name="snake">The name in snake case.</param>
    [Theory]
    [InlineData("motor_speed", "MotorSpeed", "motorSpeed", "motor_speed")]
    [InlineData("motorSpeed", "MotorSpeed", "motorSpeed", "motor_speed")]
    [InlineData("PIDController2Gain", "PidController2Gain", "pidController2Gain", "pid_controller2_gain")]
    [InlineData("LED_GREEN", "LedGreen", "ledGreen", "led_green")]
    [InlineData("i2c_bus", "I2cBus", "i2cBus", "i2c_bus")]
    [InlineData("adc_1_2", "Adc1_2", "adc1_2", "adc_1_2")]
    [InlineData("adc_12", "Adc12", "adc12", "adc_12")]
    [InlineData("__private", "Private", "private", "private")]
    [InlineData("kP", "KP", "kP", "k_p")]
    [InlineData("x", "X", "x", "x")]
    [InlineData("_", "_", "_", "_")]
    public void Cases(string name, string pascal, string camel, string snake)
    {
        Assert.Equal(name, NameConverter.ConvertCase(name, NameCase.Keep));
        Assert.Equal(pascal, NameConverter.ConvertCase(name, NameCase.Pascal));
        Assert.Equal(camel, NameConverter.ConvertCase(name, NameCase.Camel));
        Assert.Equal(snake, NameConverter.ConvertCase(name, NameCase.Snake));
        Assert.Equal(snake.ToUpperInvariant(), NameConverter.ConvertCase(name, NameCase.UpperSnake));
    }

    /// <summary>One prefix and one suffix are removed before the conversion, but never the whole name.</summary>
    /// <param name="name">The C name.</param>
    /// <param name="expected">The converted name.</param>
    [Theory]
    [InlineData("g_motor_t", "MyMotorType")]
    [InlineData("motor_T", "MyMotorType")]
    [InlineData("g_g_x", "MyGXType")]
    [InlineData("_t", "MyTType")]
    [InlineData("g_", "MyGType")]
    public void Rules(string name, string expected)
    {
        NamingRule rule = new NamingRule { StripPrefix = ["g_"], StripSuffix = ["_t", "_T"], Case = NameCase.Pascal, Prefix = "My", Suffix = "Type" };

        Assert.Equal(expected, NameConverter.Convert(name, rule));
    }
}
