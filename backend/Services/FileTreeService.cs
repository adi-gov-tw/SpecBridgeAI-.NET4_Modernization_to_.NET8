using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Services
{
    public class FileTreeService: IFileTreeInterface
    {
        public FrontendFileNode ConvertDirectoryNodeToFrontendFileNode(DirectoryNode directoryNode)
        {
            var frontendNode = new FrontendFileNode
            {
                Name = directoryNode.Name,
                Type = "directory",
                Children = new List<FrontendFileNode>()
            };

            foreach (var childDir in directoryNode.SubDirectories)
            {
                frontendNode.Children.Add(ConvertDirectoryNodeToFrontendFileNode(childDir));
            }

            foreach (var file in directoryNode.Files)
            {
                frontendNode.Children.Add(new FrontendFileNode
                {
                    Name = file.Name,
                    Type = "file",
                    Children = new List<FrontendFileNode>() // Files do not have children
                });
            }

            return frontendNode;
        }
    }
}
