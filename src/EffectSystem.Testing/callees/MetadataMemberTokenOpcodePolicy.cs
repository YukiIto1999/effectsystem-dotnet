using System.Collections.Frozen;
using System.Reflection.Emit;
using System.Reflection.Metadata;

namespace EffectSystem.Testing.Callees;

/// <summary>メンバートークンを持つ IL 命令の、検査方法ごとの分類</summary>
internal static class MetadataMemberTokenOpcodePolicy
{
    /// <summary>walker が処理する member token opcode</summary>
    private static readonly FrozenSet<ILOpCode> HandledMemberTokens =
        new HashSet<ILOpCode>
        {
            ILOpCode.Call,
            ILOpCode.Callvirt,
            ILOpCode.Newobj,
            ILOpCode.Ldftn,
            ILOpCode.Ldvirtftn,
            ILOpCode.Ldsfld,
            ILOpCode.Ldsflda,
            ILOpCode.Stsfld,
            ILOpCode.Ldfld,
            ILOpCode.Ldflda,
            ILOpCode.Stfld,
            ILOpCode.Ldtoken,
            ILOpCode.Calli,
            ILOpCode.Jmp,
        }.ToFrozenSet();

    /// <summary>静的な許可リストと照合できない IL 命令</summary>
    private static readonly FrozenSet<ILOpCode> UnconditionalRed =
        new HashSet<ILOpCode>
        {
            ILOpCode.Calli,
            ILOpCode.Jmp,
        }.ToFrozenSet();

    /// <summary>member token opcode の処理対象判定</summary>
    /// <param name="opCode">判定する IL opcode</param>
    /// <returns>walker が処理するなら true</returns>
    internal static bool Handles(ILOpCode opCode) =>
        HandledMemberTokens.Contains(opCode);

    /// <summary>IL 命令が静的な許可リストと照合できないかの判定</summary>
    /// <param name="opCode">判定する IL opcode</param>
    /// <returns>無条件拒否するなら true</returns>
    internal static bool IsUnconditionalRed(ILOpCode opCode) =>
        UnconditionalRed.Contains(opCode);

    /// <summary>member token opcode の完全性違反</summary>
    /// <returns>安定化した未処理 opcode 違反</returns>
    internal static IReadOnlyList<string> CompletenessViolations() =>
        MetadataOpcodeTable.AllOpCodes()
            .Where(opCode => opCode.OperandType is
                OperandType.InlineMethod or
                OperandType.InlineField or
                OperandType.InlineTok or
                OperandType.InlineSig)
            .Select(opCode => (ILOpCode)(ushort)opCode.Value)
            .Where(opCode => !HandledMemberTokens.Contains(opCode))
            .Distinct()
            .Select(opCode => $"未処理 member-token opcode: {opCode}")
            .Order(StringComparer.Ordinal)
            .ToArray();
}
