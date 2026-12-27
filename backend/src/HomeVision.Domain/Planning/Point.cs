namespace HomeVision.Domain.Planning;

/// <summary>Точка чертежа в миллиметрах. X растёт вправо, Y — вниз (Г-02).</summary>
public readonly record struct Point(int X, int Y);
