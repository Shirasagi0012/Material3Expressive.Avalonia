namespace ComposeAnimation.Runtime;

/// <summary>Motion state: value and velocity at a point in time.</summary>
internal readonly record struct Motion(double Value, double Velocity);

/// <summary>
/// Simulates spring physics, and allows querying the motion (i.e. value and velocity) at a certain
/// time in the future based on the starting velocity and value, using an analytical approach.
/// </summary>
internal readonly struct SpringSimulation(double dampingRatio, double stiffness)
{
    private readonly double _naturalFreq = Math.Sqrt(stiffness);

    /// <summary>Returns the spring position and velocity after <paramref name="deltaT"/>.</summary>
    public Motion UpdateValues(double lastDisplacement, double finalPosition, double lastVelocity, double deltaT,
        bool singlePrecision)
    {
        var adjustedDisplacement = singlePrecision
            ? (float)lastDisplacement - (float)finalPosition : lastDisplacement - finalPosition;
        if (singlePrecision) lastVelocity = (float)lastVelocity;
        var dampingRatioSquared = dampingRatio * dampingRatio;
        var r = -dampingRatio * _naturalFreq;

        double displacement;
        double currentVelocity;

        if (dampingRatio > 1)
        {
            // Over-damped.
            var s = _naturalFreq * Math.Sqrt(dampingRatioSquared - 1);
            var gammaPlus = r + s;
            var gammaMinus = r - s;

            var coeffB = (gammaMinus * adjustedDisplacement - lastVelocity) / (gammaMinus - gammaPlus);
            var coeffA = adjustedDisplacement - coeffB;

            displacement = coeffA * Math.Exp(gammaMinus * deltaT) + coeffB * Math.Exp(gammaPlus * deltaT);
            currentVelocity = coeffA * gammaMinus * Math.Exp(gammaMinus * deltaT) +
                coeffB * gammaPlus * Math.Exp(gammaPlus * deltaT);
        }
        else if (dampingRatio == 1.0)
        {
            // Critically damped.
            var coeffA = adjustedDisplacement;
            var coeffB = lastVelocity + _naturalFreq * adjustedDisplacement;
            var nFdT = -_naturalFreq * deltaT;

            displacement = (coeffA + coeffB * deltaT) * Math.Exp(nFdT);
            currentVelocity = (coeffA + coeffB * deltaT) * Math.Exp(nFdT) * -_naturalFreq +
                coeffB * Math.Exp(nFdT);
        }
        else
        {
            // Under-damped.
            var dampedFreq = _naturalFreq * Math.Sqrt(1 - dampingRatioSquared);
            var cosCoeff = adjustedDisplacement;
            var sinCoeff = 1 / dampedFreq * (-r * adjustedDisplacement + lastVelocity);
            var dFdT = dampedFreq * deltaT;

            displacement = Math.Exp(r * deltaT) * (cosCoeff * Math.Cos(dFdT) + sinCoeff * Math.Sin(dFdT));
            currentVelocity = displacement * r +
                Math.Exp(r * deltaT) * (-dampedFreq * cosCoeff * Math.Sin(dFdT) + dampedFreq * sinCoeff * Math.Cos(dFdT));
        }

        return singlePrecision
            ? new Motion((float)(displacement + finalPosition), (float)currentVelocity)
            : new Motion(displacement + finalPosition, currentVelocity);
    }
}
