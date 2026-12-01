using Autodesk.Revit.DB;

namespace BIMlify.SmartOpenings;

internal sealed class OpeningFailureHandling : IFailuresPreprocessor
{
	internal string Description;

	internal static OpeningFailureHandling Attach(Transaction transaction)
	{
		FailureHandlingOptions failureHandlingOptions = transaction.GetFailureHandlingOptions();
		OpeningFailureHandling openingFailureHandling = new OpeningFailureHandling();
		failureHandlingOptions.SetFailuresPreprocessor((IFailuresPreprocessor)(object)openingFailureHandling);
		failureHandlingOptions.SetClearAfterRollback(true);
		transaction.SetFailureHandlingOptions(failureHandlingOptions);
		return openingFailureHandling;
	}

	public FailureProcessingResult PreprocessFailures(FailuresAccessor accessor)
	{
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Invalid comparison between Unknown and I4
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		bool flag = false;
		foreach (FailureMessageAccessor failureMessage in accessor.GetFailureMessages())
		{
			if ((int)failureMessage.GetSeverity() == 1)
			{
				accessor.DeleteWarning(failureMessage);
				continue;
			}
			flag = true;
			Description = Description ?? failureMessage.GetDescriptionText();
		}
		return (FailureProcessingResult)(flag ? 2 : 0);
	}
}
