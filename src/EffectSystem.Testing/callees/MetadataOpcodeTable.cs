using System.Collections.Frozen;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;

namespace EffectSystem.Testing.Callees;

/// <summary>platform IL opcode の operand 表</summary>
internal static class MetadataOpcodeTable
{
    /// <summary>IL opcode ごとの operand 種別</summary>
    private static readonly FrozenDictionary<ILOpCode, OperandType>
        OperandTypes = AllOpCodes().ToFrozenDictionary(
            opCode => (ILOpCode)(ushort)opCode.Value,
            opCode => opCode.OperandType);

    /// <summary>IL opcode の operand 種別解決</summary>
    /// <param name="opCode">解決する IL opcode</param>
    /// <param name="operandType">解決した operand 種別</param>
    /// <returns>platform opcode 表に存在すれば true</returns>
    internal static bool TryGetOperandType(
        ILOpCode opCode,
        out OperandType operandType) =>
        OperandTypes.TryGetValue(opCode, out operandType);

    /// <summary>platform IL opcode の列挙</summary>
    /// <returns>runtime が公開する IL opcode</returns>
    internal static IEnumerable<OpCode> AllOpCodes() =>
        typeof(OpCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => field.GetValue(null))
            .OfType<OpCode>();
}
