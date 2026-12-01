using Autodesk.Revit.DB;

namespace BIMlify.CleanerUi;

internal sealed class CleanupFailureHandling : IFailuresPreprocessor
{
	internal static void Attach(Transaction transaction)
	{
		FailureHandlingOptions failureHandlingOptions = transaction.GetFailureHandlingOptions().SetClearAfterRollback(true).SetFailuresPreprocessor((IFailuresPreprocessor)(object)new CleanupFailureHandling());
		transaction.SetFailureHandlingOptions(failureHandlingOptions);
	}

	public FailureProcessingResult PreprocessFailures(FailuresAccessor accessor)
	{
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Invalid comparison between Unknown and I4
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		bool flag = false;
		foreach (FailureMessageAccessor failureMessage in accessor.GetFailureMessages())
		{
			if ((int)failureMessage.GetSeverity() == 1)
			{
				accessor.DeleteWarning(failureMessage);
			}
			else
			{
				flag = true;
			}
		}
		return (FailureProcessingResult)(flag ? 2 : 0);
	}
}
