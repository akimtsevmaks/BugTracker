using FluentValidation;

namespace Tracker.Validation;

public sealed class UploadFilesValidator : AbstractValidator<IFormFileCollection>
{
    public UploadFilesValidator()
    {
        RuleForEach(files => files)
            .Must(file => !string.IsNullOrWhiteSpace(Path.GetFileName(file.FileName.Replace('\\', '/'))))
            .WithMessage("У файла должно быть имя")
            .Must(file => file.Length <= 3 * 1024 * 1024)
            .WithMessage("Размер каждого файла должен быть не больше 3 МБ")
            .OverridePropertyName("files");
    }
}