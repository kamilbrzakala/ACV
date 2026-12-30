exists (select 1
  from DialogParameterSet s
  join DialogParameter p on p.UID_DialogParameterSet = s.UID_DialogParameterSet
  join Person t on t.UID_Person = p.ParameterValue
  where s.ObjectKeyUsedBy = PersonWantsOrg.XObjectKey
    and p.ParameterName = N'TargetIdentity'
    and t.@RULE@)
