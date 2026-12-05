using System;

[Flags]
public enum UnlockFlag
{
    None = 0,
    BeatVolcanoBiom    = 1 << 0,
    Spend7777GoldInRun = 1 << 1,
    MaxHPThreshold300  = 1 << 2,
    BeatVoidBiom       = 1 << 3,
    FigureB_Pawn       = 1 << 4,
    FigureB_Burnthead  = 1 << 5,
    FigureB_Christina  = 1 << 6,
    FigureB_Clovis     = 1 << 7,
    FigureB_Cobico     = 1 << 8,
}