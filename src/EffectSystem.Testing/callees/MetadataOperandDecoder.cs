using System.Reflection.Emit;
using System.Reflection.Metadata;

namespace EffectSystem.Testing.Callees;

/// <summary>IL operand の境界検査付き decoder</summary>
internal static class MetadataOperandDecoder
{
    /// <summary>次の opcode の安全な読み取り</summary>
    /// <param name="reader">method body の IL reader</param>
    /// <param name="opCode">読み取った opcode</param>
    /// <param name="operandType">opcode の operand 種別</param>
    /// <param name="error">decode 不能の理由</param>
    /// <returns>opcode を読み取れた場合は true</returns>
    internal static bool TryReadOpCode(
        ref BlobReader reader,
        out ILOpCode opCode,
        out OperandType operandType,
        out string? error)
    {
        opCode = default;
        operandType = default;
        error = null;

        if (reader.RemainingBytes < 1)
        {
            error = "truncated opcode";
            return false;
        }

        var first = reader.ReadByte();
        if (first == 0xFE)
        {
            if (reader.RemainingBytes < 1)
            {
                error = "単独 0xFE";
                return false;
            }

            opCode = (ILOpCode)(0xFE00 | reader.ReadByte());
        }
        else
        {
            opCode = (ILOpCode)first;
        }

        if (MetadataOpcodeTable.TryGetOperandType(
                opCode,
                out operandType))
        {
            return true;
        }

        error = $"未知 opcode 0x{(ushort)opCode:X4}";
        return false;
    }

    /// <summary>metadata token の安全な読み取り</summary>
    /// <param name="reader">method body の IL reader</param>
    /// <param name="token">読み取った metadata token</param>
    /// <param name="error">decode 不能の理由</param>
    /// <returns>token を読み取れた場合は true</returns>
    internal static bool TryReadToken(
        ref BlobReader reader,
        out int token,
        out string? error)
    {
        token = 0;
        if (reader.RemainingBytes < sizeof(int))
        {
            error = "truncated member token";
            return false;
        }

        token = reader.ReadInt32();
        error = null;
        return true;
    }

    /// <summary>callee でない operand の安全な読み飛ばし</summary>
    /// <param name="reader">method body の IL reader</param>
    /// <param name="operandType">読み飛ばす operand 種別</param>
    /// <param name="error">decode 不能の理由</param>
    /// <returns>operand 全体を読み飛ばせた場合は true</returns>
    internal static bool TrySkipOperand(
        ref BlobReader reader,
        OperandType operandType,
        out string? error)
    {
        if (operandType == OperandType.InlineSwitch)
            return TrySkipSwitch(ref reader, out error);

        var size = OperandSize(operandType);
        if (size < 0)
        {
            error = $"未知 operand {operandType}";
            return false;
        }

        if (reader.RemainingBytes < size)
        {
            error = $"truncated operand {operandType}";
            return false;
        }

        reader.Offset += size;
        error = null;
        return true;
    }

    /// <summary>switch operand の安全な読み飛ばし</summary>
    /// <param name="reader">method body の IL reader</param>
    /// <param name="error">decode 不能の理由</param>
    /// <returns>switch operand を読み飛ばせた場合は true</returns>
    private static bool TrySkipSwitch(
        ref BlobReader reader,
        out string? error)
    {
        if (reader.RemainingBytes < sizeof(int))
        {
            error = "truncated switch count";
            return false;
        }

        var count = reader.ReadInt32();
        if (count < 0)
        {
            error = "不正 switch count";
            return false;
        }

        int size;
        try
        {
            size = checked(count * sizeof(int));
        }
        catch (OverflowException)
        {
            error = "switch operand overflow";
            return false;
        }

        if (reader.RemainingBytes < size)
        {
            error = "truncated switch targets";
            return false;
        }

        reader.Offset += size;
        error = null;
        return true;
    }

    /// <summary>固定長 operand の byte 数解決</summary>
    /// <param name="operandType">解決する operand 種別</param>
    /// <returns>固定 byte 数</returns>
    private static int OperandSize(OperandType operandType) =>
        operandType switch
        {
            OperandType.InlineNone => 0,
            OperandType.ShortInlineBrTarget or
                OperandType.ShortInlineI or
                OperandType.ShortInlineVar => 1,
            OperandType.InlineVar => 2,
            OperandType.InlineBrTarget or
                OperandType.InlineI or
                OperandType.InlineType or
                OperandType.InlineString or
                OperandType.ShortInlineR or
                OperandType.InlineField or
                OperandType.InlineMethod or
                OperandType.InlineSig or
                OperandType.InlineTok => 4,
            OperandType.InlineI8 or OperandType.InlineR => 8,
            _ => -1,
        };
}
