using System.Reflection.Metadata;

namespace EffectSystem.Testing.Callees;

/// <summary>metadata method body の IL instruction walker</summary>
internal static class MetadataInstructionWalker
{
    /// <summary>IL instruction 列の走査</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="il">method body の IL reader</param>
    /// <param name="origin">callee の起点 member</param>
    /// <param name="scan">metadata 走査指定</param>
    /// <param name="callees">metadata callee の追加先</param>
    internal static void Walk(
        MetadataReader reader,
        ref BlobReader il,
        string origin,
        MetadataCalleeScan scan,
        List<MetadataCallee> callees)
    {
        while (il.RemainingBytes > 0)
        {
            if (!MetadataOperandDecoder.TryReadOpCode(
                    ref il,
                    out var opCode,
                    out var operandType,
                    out var opcodeError))
            {
                callees.Add(MetadataCallee.Failure(
                    origin,
                    opcodeError ?? "opcode decode 不能"));
                return;
            }

            if (!MetadataMemberTokenOpcodePolicy.Handles(opCode))
            {
                if (MetadataOperandDecoder.TrySkipOperand(
                        ref il,
                        operandType,
                        out var operandError))
                {
                    continue;
                }

                callees.Add(MetadataCallee.Failure(
                    origin,
                    operandError ?? "operand decode 不能"));
                return;
            }

            if (!MetadataOperandDecoder.TryReadToken(
                    ref il,
                    out var token,
                    out var tokenError))
            {
                callees.Add(MetadataCallee.Failure(
                    origin,
                    tokenError ?? "member token decode 不能"));
                return;
            }

            if (MetadataMemberTokenOpcodePolicy.IsUnconditionalRed(opCode))
            {
                // function pointer 原語は呼び先を台帳で閉じられないため無条件拒否する
                callees.Add(MetadataCallee.Failure(
                    origin,
                    $"{opCode} は台帳で許可不能"));
                continue;
            }

            MetadataMemberTokenResolver.Resolve(
                reader,
                token,
                opCode,
                origin,
                scan,
                callees);
        }
    }
}
