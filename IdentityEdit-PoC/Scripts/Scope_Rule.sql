UID_FirmPartner in (
  select f.UID_FirmPartner
    from PersonInAERole r
    join AERole a on a.UID_AERole = r.UID_AERole
    join ObjectHasExtendedAttribute h on h.ObjectKeyOfObject = a.XObjectKey and h.XMarkedForDeletion = 0
    join ExtendedAttribute x on x.UID_ExtendedAttribute = h.UID_ExtendedAttribute
    join ExtendedAttributeGroup g on g.UID_ExtendedAttributeGroup = x.UID_ExtendedAttributeGroup
    join FirmPartner f on f.Ident_FirmPartner = x.Ident_ExtendedAttribute
   where r.UID_Person = @EDITOR@
     and r.XOrigin > 0
     and a.FullPath like N'Custom\Identity data editors\%'
     and g.Ident_ExtendedAttributeGroup = N'Identity editor companies')
