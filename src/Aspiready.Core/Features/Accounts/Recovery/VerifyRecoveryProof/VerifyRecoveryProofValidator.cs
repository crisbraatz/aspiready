using Aspiready.Core.Features.Accounts.RecoveryKey;

using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Recovery.VerifyRecoveryProof;

public sealed class VerifyRecoveryProofValidator : AbstractValidator<VerifyRecoveryProofCommand>
{
    public const string CodeFormatCode = "recovery.code.format";

    public const string KeyFormatCode = "recovery.key.format";

    public VerifyRecoveryProofValidator()
    {
        _ = RuleFor(command => command.Code)
            .Must(code => RecoveryCode.Normalize(code) is not null)
            .WithErrorCode(CodeFormatCode);

        _ = RuleFor(command => command.RecoveryKey)
            .Must(key => RecoveryKeyGenerator.Normalize(key) is not null)
            .WithErrorCode(KeyFormatCode);
    }
}