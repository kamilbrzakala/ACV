' Company is checked again: the identity may have moved while the request waited for approval.
Dim f As ISqlFormatter = Connection.SqlFormatter
Value = f.AndRelation(f.UidComparison("UID_Person", Convert.ToString(values("pTarget"))), _
	CCC_IdentityEdit_ScopeWhere($UID_PersonInserted$))
