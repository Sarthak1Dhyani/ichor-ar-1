using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ScriptableObject — stores the base stats for one class.
/// Create one asset per class: TankData, SwordsmanData, ArcherData.
/// </summary>
[CreateAssetMenu(fileName = "PieceData", menuName = "HexChess/PieceData")]
public class PieceData : ScriptableObject
{
    [Header("Identity")]
    public PieceClass pieceClass;
    public string     displayName;
    public Sprite     sprite;       // piece visual — assign later

    [Header("Stats")]
    public int maxHP    = 100;
    public int attack   = 10;
    public int defence  = 0;
    public int movement = 1;

    /// <summary>
    /// Calculates damage dealt TO a defender.
    /// Formula: max(0, attacker.attack - defender.defence)
    /// </summary>
    public static int CalculateDamage(PieceData attacker, PieceData defender)
    {
        return Mathf.Max(0, attacker.attack - defender.defence);
    }
}

/// <summary>
/// The three playable classes.
/// </summary>
public enum PieceClass
{
    Swordsman,
    Tank,
    Archer
}

/// <summary>
/// Which player owns a piece or a capture cluster.
/// </summary>
public enum PlayerOwner
{
    None,
    Player1,
    Player2
}