' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.VisualStudio.Shell.Interop

Namespace Microsoft.VisualStudio.LanguageServices.VisualBasic.ProjectSystemShim
    ''' <summary>
    ''' Separate hierarchy-event sink for traditional VB evaluated-option invalidation.
    ''' This leaves the base legacy-project hierarchy handling unchanged.
    ''' </summary>
    Friend NotInheritable Class TraditionalVisualBasicEvaluatedOptionHierarchyEvents
        Implements IVsHierarchyEvents

        Private ReadOnly _processor As VisualBasicProject.OptionsProcessor

        Public Sub New(processor As VisualBasicProject.OptionsProcessor)
            _processor = processor
        End Sub

        Public Function OnPropertyChanged(itemid As UInteger, propid As Integer, flags As UInteger) As Integer Implements IVsHierarchyEvents.OnPropertyChanged
            If itemid = CUInt(VSConstants.VSITEMID.Root) Then
                _processor?.InvalidateSnapshotAndRefresh()
            End If

            Return VSConstants.S_OK
        End Function

        Public Function OnInvalidateIcon(hicon As IntPtr) As Integer Implements IVsHierarchyEvents.OnInvalidateIcon
            Return VSConstants.E_NOTIMPL
        End Function

        Public Function OnInvalidateItems(itemidParent As UInteger) As Integer Implements IVsHierarchyEvents.OnInvalidateItems
            Return VSConstants.E_NOTIMPL
        End Function

        Public Function OnItemAdded(itemidParent As UInteger, itemidSiblingPrev As UInteger, itemidAdded As UInteger) As Integer Implements IVsHierarchyEvents.OnItemAdded
            Return VSConstants.E_NOTIMPL
        End Function

        Public Function OnItemDeleted(itemid As UInteger) As Integer Implements IVsHierarchyEvents.OnItemDeleted
            Return VSConstants.E_NOTIMPL
        End Function

        Public Function OnItemsAppended(itemidParent As UInteger) As Integer Implements IVsHierarchyEvents.OnItemsAppended
            Return VSConstants.E_NOTIMPL
        End Function
    End Class
End Namespace
