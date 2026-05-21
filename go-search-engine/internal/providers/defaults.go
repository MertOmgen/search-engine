package providers

type Definition struct {
	Name    string
	Code    string
	BaseURL string
}

func Defaults(jsonURL, xmlURL string) []Definition {
	return []Definition{
		{
			Name:    "JSON Provider",
			Code:    "json-provider",
			BaseURL: jsonURL,
		},
		{
			Name:    "XML Provider",
			Code:    "xml-provider",
			BaseURL: xmlURL,
		},
	}
}
